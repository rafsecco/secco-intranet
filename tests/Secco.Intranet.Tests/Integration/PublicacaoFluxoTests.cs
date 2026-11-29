using System.Net;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Domain;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Tests.Integration.TestAuthentication;
using Secco.Intranet.Tests.Support;
using Secco.SDK.AspNetCore.Tenancy;
using Secco.SharedKernel.Constants;
using Secco.SharedKernel.Pagination;
using Secco.SharedKernel.Results;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Fluxo real de publicação sobre o host completo: publicar aparece no mural, agendar não
/// aparece, arquivar sai.
/// </summary>
public class PublicacaoFluxoTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync()
	{
		factory.ResolvedorDePermissoes = null;

		return Task.CompletedTask;
	}

	private HttpClient CriarCliente()
	{
		var client = factory.CreateClient();
		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.Header, "intranet-admin");

		return client;
	}

	private static async Task<string> TokenAsync(HttpClient client, string url)
	{
		var html = await client.GetStringAsync(url);
		var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");

		token.Success.Should().BeTrue($"a página {url} precisa trazer o token antifalsificação");

		return token.Groups[1].Value;
	}

	private static async Task CriarSetorAsync(HttpClient client, string slug)
	{
		var token = await TokenAsync(client, "/Setores/Create");

		var resposta = await client.PostAsync("/Setores/Create", new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("Nome", $"Setor {slug}"),
			new KeyValuePair<string, string>("Slug", slug),
			new KeyValuePair<string, string>("__RequestVerificationToken", token),
		]));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	private static async Task PublicarAsync(HttpClient client, string slug, string titulo, DateTime publicadoEm)
	{
		var token = await TokenAsync(client, $"/{slug}/avisos");

		var resposta = await client.PostAsync($"/{slug}/avisos", new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("Form.Titulo", titulo),
			new KeyValuePair<string, string>("Form.Corpo", "Corpo em **markdown**."),
			new KeyValuePair<string, string>("Form.Tipo", "0"),
			new KeyValuePair<string, string>("Form.Visibilidade", "1"),
			new KeyValuePair<string, string>("Form.Prioridade", "0"),
			new KeyValuePair<string, string>("Form.PublicadoEm", publicadoEm.ToString("yyyy-MM-ddTHH:mm")),
			new KeyValuePair<string, string>("__RequestVerificationToken", token),
		]));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK, "salvar redireciona de volta para a aba");
	}

	[Fact]
	public async Task Publicar_DataEHoraNoFormatoBrasileiro_EntraNoAr()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"Comunicado {Guid.NewGuid():N}"[..24];
		await CriarSetorAsync(client, slug);

		var formulario = await client.GetStringAsync($"/{slug}/avisos");
		formulario.Should().Contain("placeholder=\"dd/mm/aaaa hh:mm\"").And.NotContain("datetime-local");

		var token = await TokenAsync(client, $"/{slug}/avisos");
		var resposta = await client.PostAsync($"/{slug}/avisos", new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("Form.Titulo", titulo),
			new KeyValuePair<string, string>("Form.Corpo", "Corpo."),
			new KeyValuePair<string, string>("Form.Tipo", "0"),
			new KeyValuePair<string, string>("Form.Visibilidade", "1"),
			new KeyValuePair<string, string>("Form.Prioridade", "0"),
			new KeyValuePair<string, string>(
				"Form.PublicadoEm", DateTime.Now.AddMinutes(-5).ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture)),
			new KeyValuePair<string, string>("__RequestVerificationToken", token),
		]));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		(await client.GetStringAsync("/")).Should().Contain(titulo);
	}

	[Fact]
	public async Task Publicada_ApareceNoMuralComOCorpoRenderizado()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"Comunicado {Guid.NewGuid():N}"[..24];

		await CriarSetorAsync(client, slug);
		await PublicarAsync(client, slug, titulo, DateTime.Now.AddMinutes(-5));

		var mural = await client.GetStringAsync("/");

		mural.Should().Contain(titulo);
		mural.Should().Contain("<strong>markdown</strong>", "o corpo é renderizado a partir do Markdown");
	}

	[Fact]
	public async Task Agendada_NaoApareceNoMuralMasApareceNaAbaDoSetor()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"Agendado {Guid.NewGuid():N}"[..24];

		await CriarSetorAsync(client, slug);
		await PublicarAsync(client, slug, titulo, DateTime.Now.AddDays(1));

		(await client.GetStringAsync("/")).Should().NotContain(titulo);

		var aba = await client.GetStringAsync($"/{slug}/avisos");
		aba.Should().Contain(titulo, "quem administra precisa ver a agendada para poder editá-la");
		aba.Should().Contain("Agendada");
	}

	[Fact]
	public async Task Arquivada_SaiDoMural()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"Arquivar {Guid.NewGuid():N}"[..24];

		await CriarSetorAsync(client, slug);
		await PublicarAsync(client, slug, titulo, DateTime.Now.AddMinutes(-5));

		var aba = await client.GetStringAsync($"/{slug}/avisos");
		var id = Regex.Match(aba, @"/avisos/([0-9a-fA-F-]{36})/arquivar").Groups[1].Value;
		id.Should().NotBeEmpty();

		var token = await TokenAsync(client, $"/{slug}/avisos");
		var resposta = await client.PostAsync(
			$"/{slug}/avisos/{id}/arquivar",
			new FormUrlEncodedContent([new KeyValuePair<string, string>("__RequestVerificationToken", token)]));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		(await client.GetStringAsync("/")).Should().NotContain(titulo);
	}

	[Fact]
	public async Task Publicar_SoTitulo_Aceita()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"So titulo {Guid.NewGuid():N}"[..24];
		await CriarSetorAsync(client, slug);
		var token = await TokenAsync(client, $"/{slug}/avisos");

		var resposta = await client.PostAsync($"/{slug}/avisos", new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("Form.Titulo", titulo),
			new KeyValuePair<string, string>("Form.Tipo", "0"),
			new KeyValuePair<string, string>("Form.Visibilidade", "1"),
			new KeyValuePair<string, string>("Form.Prioridade", "0"),
			new KeyValuePair<string, string>("Form.PublicadoEm", DateTime.Now.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm")),
			new KeyValuePair<string, string>("__RequestVerificationToken", token),
		]));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		(await client.GetStringAsync("/")).Should().Contain(titulo);
	}

	[Fact]
	public async Task Publicar_CorpoNoLimite_Aceita()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"No limite {Guid.NewGuid():N}"[..24];
		await CriarSetorAsync(client, slug);
		var token = await TokenAsync(client, $"/{slug}/avisos");

		var resposta = await client.PostAsync($"/{slug}/avisos", FormularioComCorpo(titulo, new string('x', 20_000), token));

		resposta.StatusCode.Should().Be(HttpStatusCode.OK);
		(await client.GetStringAsync("/")).Should().Contain(titulo);
	}

	[Fact]
	public async Task Publicar_CorpoAcimaDoLimite_Recusa()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"Acima do limite {Guid.NewGuid():N}"[..24];
		await CriarSetorAsync(client, slug);
		var token = await TokenAsync(client, $"/{slug}/avisos");

		var resposta = await client.PostAsync($"/{slug}/avisos", FormularioComCorpo(titulo, new string('x', 20_001), token));

		WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()).Should().Contain("O corpo excede o limite de 20000 caracteres.");
		(await client.GetStringAsync("/")).Should().NotContain(titulo);
	}

	[Fact]
	public async Task Publicar_TabelaAcimaDoLimite_RecusaComAMensagem()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"Tabela grande {Guid.NewGuid():N}"[..24];
		await CriarSetorAsync(client, slug);
		var token = await TokenAsync(client, $"/{slug}/avisos");
		var corpo = ("|" + string.Concat(Enumerable.Repeat("a|", 2500)) + "\n" + string.Concat(Enumerable.Repeat("|\n", 5000)));

		var resposta = await client.PostAsync($"/{slug}/avisos", FormularioComCorpo(titulo, corpo, token));

		WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync())
			.Should().Contain("A tabela é grande demais: o limite é de 10000 células. Envie-a como imagem.");
		(await client.GetStringAsync("/")).Should().NotContain(titulo);
	}

	private static FormUrlEncodedContent FormularioComCorpo(string titulo, string corpo, string token) => new(
	[
		new KeyValuePair<string, string>("Form.Titulo", titulo),
		new KeyValuePair<string, string>("Form.Corpo", corpo),
		new KeyValuePair<string, string>("Form.Tipo", "0"),
		new KeyValuePair<string, string>("Form.Visibilidade", "1"),
		new KeyValuePair<string, string>("Form.Prioridade", "0"),
		new KeyValuePair<string, string>("Form.PublicadoEm", DateTime.Now.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm")),
		new KeyValuePair<string, string>("__RequestVerificationToken", token),
	]);

	[Fact]
	public async Task Publicar_SemTitulo_Recusa()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var corpo = $"Sem titulo {Guid.NewGuid():N}";
		await CriarSetorAsync(client, slug);
		var token = await TokenAsync(client, $"/{slug}/avisos");

		var resposta = await client.PostAsync($"/{slug}/avisos", new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("Form.Corpo", corpo),
			new KeyValuePair<string, string>("Form.Tipo", "0"),
			new KeyValuePair<string, string>("Form.Visibilidade", "1"),
			new KeyValuePair<string, string>("Form.Prioridade", "0"),
			new KeyValuePair<string, string>("Form.PublicadoEm", DateTime.Now.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm")),
			new KeyValuePair<string, string>("__RequestVerificationToken", token),
		]));

		WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()).Should().Contain("O título é obrigatório.");
		(await client.GetStringAsync("/")).Should().NotContain(corpo);
	}

	[Fact]
	public async Task Mural_AvisoSemTexto_NaoDesenhaCorpoVazio()
	{
		var client = CriarCliente();
		var slug = $"avisos-{Guid.NewGuid():N}"[..20];
		var titulo = $"Sem texto {Guid.NewGuid():N}"[..24];
		await CriarSetorAsync(client, slug);
		var token = await TokenAsync(client, $"/{slug}/avisos");

		await client.PostAsync($"/{slug}/avisos", new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("Form.Titulo", titulo),
			new KeyValuePair<string, string>("Form.Tipo", "0"),
			new KeyValuePair<string, string>("Form.Visibilidade", "1"),
			new KeyValuePair<string, string>("Form.Prioridade", "0"),
			new KeyValuePair<string, string>("Form.PublicadoEm", DateTime.Now.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm")),
			new KeyValuePair<string, string>("__RequestVerificationToken", token),
		]));

		var mural = await client.GetStringAsync("/");

		mural.Should().Contain(titulo);
		mural.Should().NotContain("<div class=\"sc-card__body\"></div>");
	}

	// --- Público por setores escolhidos e votação -----------------------------------------------

	private readonly PermissionResolverDeTeste _resolvedor = new();

	private sealed record SetorSemeado(Guid Id, string Slug);

	private AsyncServiceScope NovoEscopo()
	{
		var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return escopo;
	}

	private async Task<SetorSemeado> SemearSetorAsync()
	{
		var slug = $"pub-{Guid.NewGuid():N}"[..20];

		await using var escopo = NovoEscopo();
		var setor = await escopo.ServiceProvider
			.GetRequiredService<CreateSetorHandler>()
			.HandleAsync(new CreateSetorCommand($"Setor {slug}", slug));
		setor.IsSuccess.Should().BeTrue();

		return new SetorSemeado(setor.Value.Id, slug);
	}

	private HttpClient ClienteLeitorDe(params SetorSemeado[] setores)
	{
		var role = $"leitor-{Guid.NewGuid():N}";

		foreach (var setor in setores)
		{
			_resolvedor.ComPermissao(role, IntranetPermissoes.Setor.Read(setor.Slug));
		}

		factory.ResolvedorDePermissoes = _resolvedor;

		var client = factory.CreateClient();
		client.DefaultRequestHeaders.Add(SeccoHeaders.TenantId, factory.TenantAlfa.ToString());
		client.DefaultRequestHeaders.Add(RolesDeTesteMiddleware.Header, role);

		return client;
	}

	private async Task<PublicacaoPublicadaDto> PublicarPorHandlerAsync(
		SetorSemeado dono,
		string titulo,
		Visibilidade visibilidade,
		IReadOnlyList<Guid>? publico = null,
		TipoPublicacao tipo = TipoPublicacao.Aviso,
		DadosDaVotacao? votacao = null,
		bool comImagem = false)
	{
		await using var escopo = NovoEscopo();
		await using var arquivo = new MemoryStream([1, 2, 3]);

		var publicada = await escopo.ServiceProvider
			.GetRequiredService<PublicarPublicacaoHandler>()
			.HandleAsync(new PublicarPublicacaoCommand(
				dono.Slug, titulo, "Corpo.", tipo, visibilidade, PrioridadePublicacao.Normal,
				DateTimeOffset.UtcNow.AddMinutes(-2), null, "teste",
				Imagem: comImagem ? new ImagemEnviada(arquivo) : null,
				SetoresDoPublico: publico, Votacao: votacao));

		publicada.IsSuccess.Should().BeTrue(publicada.IsFailure ? publicada.Error.Description : string.Empty);

		return publicada.Value;
	}

	[Fact]
	public async Task SetoresEscolhidos_ApareceSoParaQuemLeAlgumEscolhido()
	{
		var dono = await SemearSetorAsync();
		var escolhidoA = await SemearSetorAsync();
		var escolhidoB = await SemearSetorAsync();
		var fora = await SemearSetorAsync();
		var titulo = $"Para dois setores {Guid.NewGuid():N}"[..30];
		await PublicarPorHandlerAsync(dono, titulo, Visibilidade.SetoresEscolhidos, [escolhidoA.Id, escolhidoB.Id]);

		(await ClienteLeitorDe(escolhidoA).GetStringAsync("/")).Should().Contain(titulo);
		(await ClienteLeitorDe(escolhidoB).GetStringAsync("/")).Should().Contain(titulo);
		(await ClienteLeitorDe(dono).GetStringAsync("/")).Should().NotContain(
			titulo, "o setor dono só vê se estiver entre os escolhidos");
		(await ClienteLeitorDe(fora).GetStringAsync("/")).Should().NotContain(titulo);
	}

	[Fact]
	public async Task SetoresEscolhidos_DetalheEImagem_404ParaQuemNaoEstaNoPublico()
	{
		var dono = await SemearSetorAsync();
		var escolhido = await SemearSetorAsync();
		var fora = await SemearSetorAsync();
		var publicada = await PublicarPorHandlerAsync(
			dono, "Aviso restrito", Visibilidade.SetoresEscolhidos, [escolhido.Id], comImagem: true);
		var id = publicada.Publicacao.Id;

		var leitorDoPublico = ClienteLeitorDe(escolhido);
		(await leitorDoPublico.GetAsync($"/publicacoes/{id}")).StatusCode.Should().Be(HttpStatusCode.OK);
		(await leitorDoPublico.GetAsync($"/publicacoes/{id}/imagem")).StatusCode.Should().Be(HttpStatusCode.OK);

		var leitorDeFora = ClienteLeitorDe(fora);
		(await leitorDeFora.GetAsync($"/publicacoes/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
		(await leitorDeFora.GetAsync($"/publicacoes/{id}/imagem")).StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task FiltroDoMural_ConcordaComPublicoDaPublicacao_ParaVariosLeitores()
	{
		var dono = await SemearSetorAsync();
		var outro = await SemearSetorAsync();
		var terceiro = await SemearSetorAsync();
		var empresa = await PublicarPorHandlerAsync(dono, "Empresa", Visibilidade.Empresa);
		var doSetor = await PublicarPorHandlerAsync(dono, "Do setor", Visibilidade.Setor);
		var escolhidos = await PublicarPorHandlerAsync(dono, "Escolhidos", Visibilidade.SetoresEscolhidos, [outro.Id]);
		var escolhidosDoOutro = await PublicarPorHandlerAsync(
			outro, "Escolhidos do outro", Visibilidade.SetoresEscolhidos, [terceiro.Id, dono.Id]);

		// Publicação, slug do dono e slugs escolhidos: o que a regra única precisa para decidir.
		var casos = new (PublicacaoDto Publicacao, string Dono, string[] Escolhidos)[]
		{
			(empresa.Publicacao, dono.Slug, []),
			(doSetor.Publicacao, dono.Slug, []),
			(escolhidos.Publicacao, dono.Slug, [outro.Slug]),
			(escolhidosDoOutro.Publicacao, outro.Slug, [terceiro.Slug, dono.Slug]),
		};

		var leitores = new string[][] { [dono.Slug], [outro.Slug], [terceiro.Slug], [], [dono.Slug, outro.Slug] };

		foreach (var slugsDoLeitor in leitores)
		{
			await using var escopo = NovoEscopo();
			var pagina = await escopo.ServiceProvider.GetRequiredService<IPublicacaoRepository>()
				.ListarNoMuralAsync(new MuralCriteria(DateTimeOffset.UtcNow, null, slugsDoLeitor, true, new PageRequest(1, 100)));

			var noMural = pagina.Items.Select(p => p.Id).ToHashSet();

			foreach (var (publicacao, slugDoDono, slugsEscolhidos) in casos)
			{
				var esperado = PublicoDaPublicacao.Ve(publicacao.Visibilidade, slugDoDono, slugsEscolhidos, slugsDoLeitor);

				noMural.Contains(publicacao.Id).Should().Be(
					esperado,
					$"{publicacao.Titulo} para o leitor [{string.Join(",", slugsDoLeitor)}]: o SQL e a regra têm de concordar");
			}
		}
	}

	[Fact]
	public async Task Publicar_SetoresEscolhidos_ComSetorInexistenteOuSemSetores_Recusa()
	{
		var dono = await SemearSetorAsync();
		await using var escopo = NovoEscopo();
		var handler = escopo.ServiceProvider.GetRequiredService<PublicarPublicacaoHandler>();

		var inexistente = await handler.HandleAsync(new PublicarPublicacaoCommand(
			dono.Slug, "Titulo", null, TipoPublicacao.Aviso, Visibilidade.SetoresEscolhidos,
			PrioridadePublicacao.Normal, DateTimeOffset.UtcNow.AddMinutes(-1), null, "teste",
			SetoresDoPublico: [Guid.NewGuid()]));

		inexistente.Error.Should().Be(IntranetErrors.Publicacoes.SetoresDoPublicoInvalidos);

		var vazio = await handler.HandleAsync(new PublicarPublicacaoCommand(
			dono.Slug, "Titulo", null, TipoPublicacao.Aviso, Visibilidade.SetoresEscolhidos,
			PrioridadePublicacao.Normal, DateTimeOffset.UtcNow.AddMinutes(-1), null, "teste"));

		vazio.Error.Should().Be(IntranetErrors.Publicacoes.SetoresDoPublicoObrigatorios);
	}

	[Fact]
	public async Task Publicar_Votacao_CriaAVotacaoJunto()
	{
		var dono = await SemearSetorAsync();
		var prazo = DateTimeOffset.UtcNow.AddDays(3);

		var publicada = await PublicarPorHandlerAsync(
			dono, "Qual dia?", Visibilidade.Empresa, tipo: TipoPublicacao.Votacao,
			votacao: new DadosDaVotacao(["Segunda", "Terça"], Secreta: true, MultiplaEscolha: false, EncerraEm: prazo));

		publicada.Publicacao.VotacaoId.Should().NotBeNull();

		await using var escopo = NovoEscopo();
		var votacao = await escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>()
			.GetPorPublicacaoAsync(publicada.Publicacao.Id);

		votacao.Should().NotBeNull();
		votacao!.Id.Should().Be(publicada.Publicacao.VotacaoId!.Value);
		votacao.Secreta.Should().BeTrue();
		votacao.Opcoes.Select(o => o.Texto).Should().Equal("Segunda", "Terça");
		votacao.EncerraEm.Should().BeCloseTo(prazo, TimeSpan.FromSeconds(1));
	}

	[Fact]
	public async Task Publicar_VotacaoSemDados_Recusa()
	{
		var dono = await SemearSetorAsync();
		await using var escopo = NovoEscopo();

		var resultado = await escopo.ServiceProvider.GetRequiredService<PublicarPublicacaoHandler>()
			.HandleAsync(new PublicarPublicacaoCommand(
				dono.Slug, "Votação", null, TipoPublicacao.Votacao, Visibilidade.Empresa,
				PrioridadePublicacao.Normal, DateTimeOffset.UtcNow.AddMinutes(-1), null, "teste"));

		resultado.Error.Should().Be(IntranetErrors.Publicacoes.VotacaoSemOpcoes);
	}

	private async Task<Result<PublicacaoDto>> EditarAsync(
		SetorSemeado dono,
		PublicacaoDto atual,
		Visibilidade visibilidade,
		IReadOnlyList<Guid>? publico,
		TipoPublicacao tipo,
		DadosDaVotacao? votacao)
	{
		await using var escopo = NovoEscopo();

		return await escopo.ServiceProvider.GetRequiredService<EditarPublicacaoHandler>()
			.HandleAsync(new EditarPublicacaoCommand(
				atual.Id, new HashSet<string>([dono.Slug]), true, atual.Titulo, atual.Corpo, tipo, visibilidade,
				atual.Prioridade, atual.PublicadoEm, null,
				SetoresDoPublico: publico, Votacao: votacao));
	}

	private async Task VotarAsync(Guid publicacaoId, string textoDaOpcao)
	{
		await using var escopo = NovoEscopo();
		var repositorio = escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>();
		var votacao = (await repositorio.GetPorPublicacaoAsync(publicacaoId))!;
		var escolhida = votacao.Opcoes.Single(o => o.Texto == textoDaOpcao).Id;

		var voto = votacao.Votar(Guid.NewGuid(), "Maria Teste", new HashSet<Guid> { escolhida }, null, null, DateTimeOffset.UtcNow);
		repositorio.Adicionar(voto.ParticipacaoNova!);

		if (voto.VotoNovo is not null)
		{
			repositorio.Adicionar(voto.VotoNovo);
		}

		await repositorio.SaveChangesAsync();
	}

	[Fact]
	public async Task Editar_DeSetoresParaEmpresa_ComVotos_MantemOsVotos_EAmpliaOPublico()
	{
		var dono = await SemearSetorAsync();
		var escolhido = await SemearSetorAsync();
		var fora = await SemearSetorAsync();
		var dados = new DadosDaVotacao(["Sim", "Não"], Secreta: false, MultiplaEscolha: false, EncerraEm: null);
		var publicada = await PublicarPorHandlerAsync(
			dono, "Ampliar o publico", Visibilidade.SetoresEscolhidos, [escolhido.Id], TipoPublicacao.Votacao, dados);
		await VotarAsync(publicada.Publicacao.Id, "Sim");

		(await ClienteLeitorDe(fora).GetAsync($"/publicacoes/{publicada.Publicacao.Id}")).StatusCode
			.Should().Be(HttpStatusCode.NotFound);

		var editada = await EditarAsync(dono, publicada.Publicacao, Visibilidade.Empresa, null, TipoPublicacao.Votacao, dados);

		editada.IsSuccess.Should().BeTrue(editada.IsFailure ? editada.Error.Description : string.Empty);
		editada.Value.SetoresDoPublico.Should().BeEmpty();
		(await ClienteLeitorDe(fora).GetAsync($"/publicacoes/{publicada.Publicacao.Id}")).StatusCode
			.Should().Be(HttpStatusCode.OK, "a visibilidade Empresa amplia o público");

		await using var escopo = NovoEscopo();
		var votacao = await escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>()
			.GetPorPublicacaoAsync(publicada.Publicacao.Id);
		votacao!.Participantes.Should().Be(1);
		votacao.Opcoes.Single(o => o.Texto == "Sim").Votos.Should().Be(1);
	}

	[Fact]
	public async Task Editar_VotacaoComVotos_TrocarOpcoes_Recusa_MudarPrazo_Aceita()
	{
		var dono = await SemearSetorAsync();
		var dados = new DadosDaVotacao(["Sim", "Não"], Secreta: false, MultiplaEscolha: false, EncerraEm: null);
		var publicada = await PublicarPorHandlerAsync(
			dono, "Com votos", Visibilidade.Empresa, tipo: TipoPublicacao.Votacao, votacao: dados);
		await VotarAsync(publicada.Publicacao.Id, "Não");
		var atual = publicada.Publicacao;

		var trocaOpcoes = await EditarAsync(
			dono, atual, Visibilidade.Empresa, null, TipoPublicacao.Votacao, dados with { Opcoes = ["Sim", "Não", "Talvez"] });
		trocaOpcoes.Error.Should().Be(IntranetErrors.Votacoes.JaTemVotos);

		var trocaMultipla = await EditarAsync(
			dono, atual, Visibilidade.Empresa, null, TipoPublicacao.Votacao, dados with { MultiplaEscolha = true });
		trocaMultipla.Error.Should().Be(IntranetErrors.Votacoes.JaTemVotos);

		var trocaTipo = await EditarAsync(dono, atual, Visibilidade.Empresa, null, TipoPublicacao.Aviso, null);
		trocaTipo.Error.Should().Be(IntranetErrors.Votacoes.JaTemVotos);

		var trocaSecreta = await EditarAsync(
			dono, atual, Visibilidade.Empresa, null, TipoPublicacao.Votacao, dados with { Secreta = true });
		trocaSecreta.Error.Should().Be(IntranetErrors.Votacoes.TipoNaoMuda);

		var prazo = DateTimeOffset.UtcNow.AddDays(5);
		var mudaPrazo = await EditarAsync(
			dono, atual, Visibilidade.Empresa, null, TipoPublicacao.Votacao, dados with { EncerraEm = prazo });
		mudaPrazo.IsSuccess.Should().BeTrue(mudaPrazo.IsFailure ? mudaPrazo.Error.Description : string.Empty);

		await using var escopo = NovoEscopo();
		var votacao = await escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>()
			.GetPorPublicacaoAsync(atual.Id);
		votacao!.EncerraEm.Should().BeCloseTo(prazo, TimeSpan.FromSeconds(1));
		votacao.Opcoes.Select(o => o.Texto).Should().Equal("Sim", "Não");
	}

	[Fact]
	public async Task Editar_VotacaoSemVotos_TrocaOpcoesEEscolhaMultipla()
	{
		var dono = await SemearSetorAsync();
		var dados = new DadosDaVotacao(["Sim", "Não"], Secreta: false, MultiplaEscolha: false, EncerraEm: null);
		var publicada = await PublicarPorHandlerAsync(
			dono, "Sem votos", Visibilidade.Empresa, tipo: TipoPublicacao.Votacao, votacao: dados);

		var editada = await EditarAsync(
			dono, publicada.Publicacao, Visibilidade.Empresa, null, TipoPublicacao.Votacao,
			dados with { Opcoes = ["A", "B", "C"], MultiplaEscolha = true });

		editada.IsSuccess.Should().BeTrue(editada.IsFailure ? editada.Error.Description : string.Empty);

		await using var escopo = NovoEscopo();
		var votacao = await escopo.ServiceProvider.GetRequiredService<IVotacaoRepository>()
			.GetPorPublicacaoAsync(publicada.Publicacao.Id);
		votacao!.Opcoes.Select(o => o.Texto).Should().Equal("A", "B", "C");
		votacao.MultiplaEscolha.Should().BeTrue();
	}
}
