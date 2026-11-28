using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Infrastructure.Armazenamento;
using Secco.SDK.AspNetCore.Tenancy;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// O motor de processos de ponta a ponta com os handlers de verdade sobre o banco do tenant e o armazenamento
/// cifrado: sem HTTP, cada ação num escopo próprio, como numa requisição.
/// </summary>
public class ProcessoFluxoTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private readonly Guid _anaId = Guid.NewGuid();
	private Guid _rh;
	private Guid _ti;
	private Guid _financeiro;
	private Guid _estranho;

	public async Task InitializeAsync()
	{
		await factory.EnsureDatabaseMigratedAsync();

		_rh = await CriarSetorAsync("rh");
		_ti = await CriarSetorAsync("ti");
		_financeiro = await CriarSetorAsync("fin");
		_estranho = await CriarSetorAsync("estranho");
	}

	public Task DisposeAsync() => Task.CompletedTask;

	private AsyncServiceScope NovoEscopo()
	{
		var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return escopo;
	}

	private async Task<T> ComEscopoAsync<T>(Func<IServiceProvider, Task<T>> acao)
	{
		await using var escopo = NovoEscopo();

		return await acao(escopo.ServiceProvider);
	}

	private async Task<Guid> CriarSetorAsync(string prefixo)
	{
		var slug = $"{prefixo}-{Guid.NewGuid():N}"[..18];
		var criado = await ComEscopoAsync(sp => sp.GetRequiredService<CreateSetorHandler>().HandleAsync(new CreateSetorCommand($"Setor {slug}", slug)));
		criado.IsSuccess.Should().BeTrue();

		return criado.Value.Id;
	}

	private static QuemAge Escritor(Guid usuario, params Guid[] setores) =>
		new(usuario, "Pessoa Teste", setores.ToHashSet(), new HashSet<Guid>(), false);

	private static IReadOnlyList<AnexoEnviado> SemAnexos => [];

	/// <summary>Cadastra o modelo e as etapas pelos handlers do setor dono; cada etapa recebe o checklist indicado.</summary>
	private async Task<Guid> CriarModeloAsync(string nome, params (string Nome, Guid Setor, int[] Depende)[] etapas)
	{
		var dono = Escritor(Guid.NewGuid(), _rh);
		var modeloId = (await ComEscopoAsync(sp => sp.GetRequiredService<CriarModeloHandler>()
			.HandleAsync(new SalvarModeloCommand(null, _rh, $"{nome} {Guid.NewGuid():N}"[..40], null, QuemPodeAbrir.SetorDono, dono)))).Value;

		var ids = new List<Guid>();

		foreach (var etapa in etapas)
		{
			IReadOnlyList<Guid> dependencias = [.. etapa.Depende.Select(i => ids[i])];
			var criada = await ComEscopoAsync(sp => sp.GetRequiredService<SalvarEtapaDoModeloHandler>().HandleAsync(
				new SalvarEtapaCommand(_rh, modeloId, null, etapa.Nome, etapa.Setor, 2, "**Siga** o roteiro", ["Confirmado"], dependencias, dono)));
			criada.IsSuccess.Should().BeTrue();
			ids.Add(criada.Value);
		}

		return modeloId;
	}

	private async Task<Guid> AbrirAsync(Guid modeloId, string titulo, QuemAge quem, IReadOnlyList<AnexoEnviado>? anexos = null)
	{
		var aberto = await ComEscopoAsync(sp => sp.GetRequiredService<AbrirCasoHandler>()
			.HandleAsync(new AbrirCasoCommand(modeloId, titulo, "Descrição", anexos ?? SemAnexos, quem)));
		aberto.IsSuccess.Should().BeTrue(aberto.IsFailure ? aberto.Error.Description : null);

		return aberto.Value;
	}

	private Task<CasoDto> ObterAsync(Guid casoId, QuemAge quem) =>
		ComEscopoAsync(async sp => (await sp.GetRequiredService<ObterCasoHandler>().HandleAsync(casoId, quem)).Value);

	/// <summary>Marca o único item e conclui a etapa pelo setor dela.</summary>
	private async Task ConcluirAsync(Guid casoId, string nomeDaEtapa, Guid setor)
	{
		var quem = Escritor(Guid.NewGuid(), setor);
		var etapa = (await ObterAsync(casoId, quem)).Etapas.Single(e => e.Nome == nomeDaEtapa);
		etapa.PodeAgir.Should().BeTrue($"a etapa \"{nomeDaEtapa}\" deve estar aberta para o setor dela");

		(await ComEscopoAsync(sp => sp.GetRequiredService<MarcarItemHandler>()
			.HandleAsync(new MarcarItemCommand(casoId, etapa.Id, 0, true, quem)))).IsSuccess.Should().BeTrue();
		(await ComEscopoAsync(sp => sp.GetRequiredService<ConcluirEtapaHandler>()
			.HandleAsync(new ConcluirEtapaCommand(casoId, etapa.Id, "Feito", SemAnexos, quem)))).IsSuccess.Should().BeTrue();
	}

	[Fact]
	public async Task Onboarding_DePontaAPonta()
	{
		// 1 -> {2, 3, 4}; 5 espera 2 e 4.
		var modeloId = await CriarModeloAsync(
			"Onboarding",
			("Contratar", _rh, []),
			("Acessos", _ti, [0]),
			("Contrato financeiro", _financeiro, [0]),
			("Crachá", _rh, [0]),
			("Boas-vindas", _rh, [1, 3]));
		var ana = Escritor(_anaId);

		// O modelo é do RH e só o RH abre: quem não escreve nele recebe "não encontrado".
		(await ComEscopoAsync(sp => sp.GetRequiredService<AbrirCasoHandler>()
			.HandleAsync(new AbrirCasoCommand(modeloId, "Entrada de Fulano", null, SemAnexos, ana))))
			.Error.Should().Be(IntranetErrors.Processos.ModeloNotFound);

		var casoId = await AbrirAsync(modeloId, "Entrada de Fulano", Escritor(_anaId, _rh));

		var aberto = await ObterAsync(casoId, ana);
		aberto.Estado.Should().Be(EstadoDoCaso.EmAndamento);
		aberto.Etapas.Where(e => e.Estado == EstadoDaEtapa.Aberta).Select(e => e.Nome).Should().Equal("Contratar");
		aberto.Etapas.Single(e => e.Nome == "Contratar").VenceEm.Should().NotBeNull();

		(await ComEscopoAsync(sp => sp.GetRequiredService<ContarPendenciasHandler>().HandleAsync(Escritor(Guid.NewGuid(), _rh)))).Should().BeGreaterThanOrEqualTo(1);

		await ConcluirAsync(casoId, "Contratar", _rh);

		var paralelas = await ObterAsync(casoId, ana);
		paralelas.Etapas.Where(e => e.Estado == EstadoDaEtapa.Aberta).Select(e => e.Nome)
			.Should().BeEquivalentTo("Acessos", "Contrato financeiro", "Crachá");
		paralelas.Etapas.Single(e => e.Nome == "Boas-vindas").Estado.Should().Be(EstadoDaEtapa.Aguardando);

		// A TI vê o caso, mas só age na etapa dela.
		var daTi = await ObterAsync(casoId, Escritor(Guid.NewGuid(), _ti));
		daTi.Etapas.Where(e => e.PodeAgir).Select(e => e.Nome).Should().Equal("Acessos");

		await ConcluirAsync(casoId, "Acessos", _ti);
		await ConcluirAsync(casoId, "Contrato financeiro", _financeiro);

		(await ObterAsync(casoId, ana)).Etapas.Single(e => e.Nome == "Boas-vindas").Estado
			.Should().Be(EstadoDaEtapa.Aguardando, "a quinta ainda espera o crachá");

		await ConcluirAsync(casoId, "Crachá", _rh);

		var antesDaUltima = await ObterAsync(casoId, ana);
		antesDaUltima.Etapas.Single(e => e.Nome == "Boas-vindas").Estado.Should().Be(EstadoDaEtapa.Aberta);
		antesDaUltima.Estado.Should().Be(EstadoDoCaso.EmAndamento);

		await ConcluirAsync(casoId, "Boas-vindas", _rh);

		var concluido = await ObterAsync(casoId, ana);
		concluido.Estado.Should().Be(EstadoDoCaso.Concluido);
		concluido.TerminadoEm.Should().NotBeNull();
		concluido.Etapas.Should().OnlyContain(e => e.Estado == EstadoDaEtapa.Concluida && e.ConcluidaEm != null && !e.PodeAgir);
		concluido.PodeCancelar.Should().BeFalse();

		var painel = await ComEscopoAsync(sp => sp.GetRequiredService<ListarPainelDeProcessosHandler>().HandleAsync(Escritor(_anaId)));
		painel.QueEuAbri.Should().ContainSingle(c => c.Id == casoId).Which.Estado.Should().Be(EstadoDoCaso.Concluido);
		painel.ComOsMeusSetores.Should().BeEmpty();
	}

	[Fact]
	public async Task Anexo_GravadoCifradoEBaixadoSoPorQuemVe()
	{
		var modeloId = await CriarModeloAsync("Com anexo", ("Receber", _rh, []), ("Conferir", _ti, [0]));
		var conteudo = Encoding.UTF8.GetBytes("marcador-secreto-do-anexo-de-processo");
		var anexo = new AnexoEnviado("combinado.txt", "application/x-qualquer", conteudo.Length, new MemoryStream(conteudo));

		var casoId = await AbrirAsync(modeloId, "Caso com anexo", Escritor(_anaId, _rh), [anexo]);

		var caso = await ObterAsync(casoId, Escritor(_anaId));
		var dto = caso.Anexos.Should().ContainSingle().Subject;
		dto.NomeDoArquivo.Should().Be("combinado.txt");
		dto.TipoDeConteudo.Should().Be("text/plain");
		dto.Tamanho.Should().Be(conteudo.Length);
		dto.EtapaId.Should().BeNull();

		// Em repouso, o arquivo está cifrado.
		string caminho;
		await using (var escopo = NovoEscopo())
		{
			caminho = (await escopo.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>().GetAsync(casoId))!.Anexos.Single().CaminhoRelativo;
		}

		var bytes = await File.ReadAllBytesAsync(Path.Combine(factory.Services.GetRequiredService<ArquivoStoreOptions>().Raiz, caminho));
		Encoding.UTF8.GetString(bytes).Should().NotContain("marcador-secreto-do-anexo-de-processo").And.StartWith("SECCOENC");

		// Quem vê o caso (quem abriu e a TI, dona de uma etapa) baixa o conteúdo original.
		foreach (var quem in new[] { Escritor(_anaId), Escritor(Guid.NewGuid(), _ti) })
		{
			using var destino = new MemoryStream();
			var baixado = await ComEscopoAsync(sp => sp.GetRequiredService<BaixarAnexoHandler>().HandleAsync(casoId, dto.Id, quem, destino));

			baixado.IsSuccess.Should().BeTrue();
			destino.ToArray().Should().Equal(conteudo);
		}

		// Quem não tem relação com o caso recebe "não encontrado" e nada é escrito.
		using var recusado = new MemoryStream();
		var negado = await ComEscopoAsync(sp => sp.GetRequiredService<BaixarAnexoHandler>()
			.HandleAsync(casoId, dto.Id, Escritor(Guid.NewGuid(), _estranho), recusado));

		negado.Error.Should().Be(IntranetErrors.Processos.CasoNotFound);
		recusado.Length.Should().Be(0);
	}
}
