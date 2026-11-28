using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Setores;
using Secco.SDK.AspNetCore.Tenancy;
using Xunit;

namespace Secco.Intranet.Tests.Integration;

/// <summary>
/// Persistência de modelos e casos de processo contra o banco de verdade: o agregado volta como foi
/// gravado (listas, autores e datas) e as consultas de pendência e de atraso filtram como esperado.
/// </summary>
public class ProcessoPersistenciaTests(IntranetWebFactory factory) : IClassFixture<IntranetWebFactory>, IAsyncLifetime
{
	private static readonly DateTimeOffset Agora = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

	private static readonly Autor Maria = new(Guid.NewGuid(), "Maria Teste");

	public async Task InitializeAsync() => await factory.EnsureDatabaseMigratedAsync();

	public Task DisposeAsync() => Task.CompletedTask;

	private AsyncServiceScope NovoEscopo()
	{
		var escopo = factory.Services.CreateAsyncScope();
		escopo.ServiceProvider.SetTenant(factory.TenantAlfa);

		return escopo;
	}

	private static DateOnly Vencimento(DateTimeOffset aberta, int prazo) =>
		DateOnly.FromDateTime(aberta.UtcDateTime).AddDays(prazo);

	private async Task<Setor> CriarSetorAsync()
	{
		var sufixo = Guid.NewGuid().ToString("N")[..12];
		var setor = new Setor($"Setor {sufixo}", $"setor-{sufixo}");

		await using var escopo = NovoEscopo();
		await escopo.ServiceProvider.GetRequiredService<ISetorRepository>().AddAsync(setor);

		return setor;
	}

	private async Task<ModeloDeProcesso> GravarModeloAsync(Setor dono, Setor segundo, string? nome = null)
	{
		var modelo = new ModeloDeProcesso(dono.Id, nome ?? $"Admissão {Guid.NewGuid():N}"[..20], "Entrada de pessoas", QuemPodeAbrir.QualquerPessoa);
		var triagem = modelo.AdicionarEtapa(new DadosDaEtapa(
			"Triagem", dono.Id, 2, "Conferir os documentos", ["Conferir RG", "Conferir CPF, comprovante e \"selo\""], null));
		modelo.AdicionarEtapa(new DadosDaEtapa("Aprovação", segundo.Id, 5, null, [], [triagem.Id]));

		await using var escopo = NovoEscopo();
		await escopo.ServiceProvider.GetRequiredService<IModeloDeProcessoRepository>().AddAsync(modelo);

		return modelo;
	}

	private async Task<CasoDeProcesso> AbrirCasoAsync(ModeloDeProcesso modelo, Setor dono, Setor segundo, Autor? autor = null, DateTimeOffset? quando = null)
	{
		var nomes = new Dictionary<Guid, string> { [dono.Id] = dono.Nome, [segundo.Id] = segundo.Nome };
		var caso = CasoDeProcesso.Abrir(modelo, nomes, $"Caso {Guid.NewGuid():N}"[..20], "Primeiro caso", autor ?? Maria, quando ?? Agora, Vencimento);

		await using var escopo = NovoEscopo();
		await escopo.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>().AddAsync(caso);

		return caso;
	}

	[Fact]
	public async Task Modelo_ComEtapasItensEDependencias_LeDeVolta()
	{
		var dono = await CriarSetorAsync();
		var segundo = await CriarSetorAsync();
		var modelo = await GravarModeloAsync(dono, segundo);

		await using var leitura = NovoEscopo();
		var lido = await leitura.ServiceProvider.GetRequiredService<IModeloDeProcessoRepository>().GetAsync(modelo.Id);

		lido.Should().NotBeNull();
		lido.SetorId.Should().Be(dono.Id);
		lido.Nome.Should().Be(modelo.Nome);
		lido.Descricao.Should().Be("Entrada de pessoas");
		lido.QuemPodeAbrir.Should().Be(QuemPodeAbrir.QualquerPessoa);
		lido.Ativo.Should().BeTrue();
		lido.Etapas.Select(e => e.Nome).Should().Equal("Triagem", "Aprovação");

		var triagem = lido.Etapas[0];
		triagem.Ordem.Should().Be(0);
		triagem.SetorResponsavelId.Should().Be(dono.Id);
		triagem.PrazoEmDias.Should().Be(2);
		triagem.Instrucoes.Should().Be("Conferir os documentos");
		triagem.Itens.Should().Equal("Conferir RG", "Conferir CPF, comprovante e \"selo\"");
		triagem.Dependencias.Should().BeEmpty();

		var aprovacao = lido.Etapas[1];
		aprovacao.Ordem.Should().Be(1);
		aprovacao.Itens.Should().BeEmpty();
		aprovacao.Dependencias.Should().Equal(triagem.Id);
	}

	[Fact]
	public async Task Caso_AbertoConcluidoComComentarioEAnexo_LeDeVolta()
	{
		var dono = await CriarSetorAsync();
		var segundo = await CriarSetorAsync();
		var modelo = await GravarModeloAsync(dono, segundo);
		var caso = await AbrirCasoAsync(modelo, dono, segundo);
		var ana = new Autor(Guid.NewGuid(), "Ana Teste");

		await using (var escrita = NovoEscopo())
		{
			var repositorio = escrita.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>();
			var carregado = await repositorio.GetAsync(caso.Id);
			var triagem = carregado!.Etapas[0];

			carregado.MarcarItem(triagem.Id, 0, true, ana, Agora.AddHours(1));
			carregado.MarcarItem(triagem.Id, 1, true, ana, Agora.AddHours(1));
			carregado.ConcluirEtapa(triagem.Id, "Tudo certo", ana, Agora.AddHours(2), Vencimento);
			carregado.Comentar("Documentos conferidos", ana, Agora.AddHours(3));
			carregado.Anexar(new AnexoDoCaso(triagem.Id, "rg.pdf", "application/pdf", 1234, "casos/rg.bin", "chave-embrulhada", ana, Agora.AddHours(4)));
			await repositorio.SaveChangesAsync();
		}

		await using var leitura = NovoEscopo();
		var lido = await leitura.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>().GetAsync(caso.Id);

		lido.Should().NotBeNull();
		lido.ModeloId.Should().Be(modelo.Id);
		lido.SetorDonoId.Should().Be(dono.Id);
		lido.NomeDoModelo.Should().Be(modelo.Nome);
		lido.Titulo.Should().Be(caso.Titulo);
		lido.Descricao.Should().Be("Primeiro caso");
		lido.AbertoPor.Should().Be(Maria);
		lido.AbertoEm.Should().Be(Agora);
		lido.Estado.Should().Be(EstadoDoCaso.EmAndamento);
		lido.Versao.Should().Be(caso.Versao + 5);

		lido.Etapas.Should().HaveCount(2);
		var triagemLida = lido.Etapas.Single(e => e.Ordem == 0);
		triagemLida.Estado.Should().Be(EstadoDaEtapa.Concluida);
		triagemLida.NomeDoSetor.Should().Be(dono.Nome);
		triagemLida.AbertaEm.Should().Be(Agora);
		triagemLida.VenceEm.Should().Be(new DateOnly(2027, 3, 3));
		triagemLida.ConcluidaPor.Should().Be(ana);
		triagemLida.ConcluidaEm.Should().Be(Agora.AddHours(2));
		triagemLida.ComentarioDaConclusao.Should().Be("Tudo certo");
		triagemLida.Itens.Select(i => i.Texto).Should().Equal("Conferir RG", "Conferir CPF, comprovante e \"selo\"");
		triagemLida.Itens.Should().OnlyContain(i => i.Marcado && i.MarcadoPor == ana && i.MarcadoEm == Agora.AddHours(1));

		var aprovacaoLida = lido.Etapas.Single(e => e.Ordem == 1);
		aprovacaoLida.Estado.Should().Be(EstadoDaEtapa.Aberta);
		aprovacaoLida.ConcluidaPor.Should().BeNull();
		aprovacaoLida.AvisoDeAtrasoEnviado.Should().BeFalse();
		aprovacaoLida.Dependencias.Should().Equal(triagemLida.Id);

		lido.Comentarios.Should().ContainSingle();
		lido.Comentarios[0].Autor.Should().Be(ana);
		lido.Comentarios[0].Texto.Should().Be("Documentos conferidos");

		lido.Anexos.Should().ContainSingle();
		lido.Anexos[0].EtapaId.Should().Be(triagemLida.Id);
		lido.Anexos[0].NomeDoArquivo.Should().Be("rg.pdf");
		lido.Anexos[0].Tamanho.Should().Be(1234);
		lido.Anexos[0].EnviadoPor.Should().Be(ana);
	}

	[Fact]
	public async Task ListarEtapasAbertasDosSetores_SoAbertasDosSetoresPedidos()
	{
		var a = await CriarSetorAsync();
		var b = await CriarSetorAsync();
		var modelo = await GravarModeloAsync(a, b);
		var casoUm = await AbrirCasoAsync(modelo, a, b);
		var casoDois = await AbrirCasoAsync(modelo, a, b);

		// No caso um a triagem (setor A) já foi concluída: a aprovação (setor B) abriu.
		await using (var escrita = NovoEscopo())
		{
			var repositorio = escrita.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>();
			var carregado = await repositorio.GetAsync(casoUm.Id);
			var triagem = carregado!.Etapas.Single(e => e.Ordem == 0);
			carregado.MarcarItem(triagem.Id, 0, true, Maria, Agora);
			carregado.MarcarItem(triagem.Id, 1, true, Maria, Agora);
			carregado.ConcluirEtapa(triagem.Id, null, Maria, Agora, Vencimento);
			await repositorio.SaveChangesAsync();
		}

		await using var leitura = NovoEscopo();
		var consulta = leitura.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>();

		var doA = await consulta.ListarEtapasAbertasDosSetoresAsync(new HashSet<Guid> { a.Id });
		doA.Should().ContainSingle();
		doA[0].CasoId.Should().Be(casoDois.Id);
		doA[0].TituloDoCaso.Should().Be(casoDois.Titulo);
		doA[0].NomeDaEtapa.Should().Be("Triagem");
		doA[0].SetorId.Should().Be(a.Id);
		doA[0].NomeDoSetor.Should().Be(a.Nome);
		doA[0].VenceEm.Should().Be(new DateOnly(2027, 3, 3));

		var doB = await consulta.ListarEtapasAbertasDosSetoresAsync(new HashSet<Guid> { b.Id });
		doB.Should().ContainSingle();
		doB[0].CasoId.Should().Be(casoUm.Id);
		doB[0].NomeDaEtapa.Should().Be("Aprovação");

		(await consulta.ListarEtapasAbertasDosSetoresAsync(new HashSet<Guid> { a.Id, b.Id })).Should().HaveCount(2);
		(await consulta.ContarEtapasAbertasDosSetoresAsync(new HashSet<Guid> { a.Id, b.Id })).Should().Be(2);
		(await consulta.ContarEtapasAbertasDosSetoresAsync(new HashSet<Guid> { a.Id })).Should().Be(1);

		(await consulta.ListarEtapasAbertasDosSetoresAsync(new HashSet<Guid>())).Should().BeEmpty();
		(await consulta.ContarEtapasAbertasDosSetoresAsync(new HashSet<Guid>())).Should().Be(0);
		(await consulta.ListarEtapasAbertasDosSetoresAsync(new HashSet<Guid> { Guid.NewGuid() })).Should().BeEmpty();
	}

	[Fact]
	public async Task ListarComEtapaVencidaSemAviso_IgnoraAvisadasENaoVencidas()
	{
		var a = await CriarSetorAsync();
		var b = await CriarSetorAsync();
		var modelo = await GravarModeloAsync(a, b);

		// A triagem tem prazo de 2 dias: aberta em 1º/03 vence em 3/03.
		var vencido = await AbrirCasoAsync(modelo, a, b, quando: Agora);
		var avisado = await AbrirCasoAsync(modelo, a, b, quando: Agora);
		var emDia = await AbrirCasoAsync(modelo, a, b, quando: Agora.AddDays(8));

		await using (var escrita = NovoEscopo())
		{
			var repositorio = escrita.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>();
			var carregado = await repositorio.GetAsync(avisado.Id);
			carregado!.RegistrarAvisoDeAtraso(carregado.Etapas.Single(e => e.Ordem == 0).Id);
			await repositorio.SaveChangesAsync();
		}

		await using var leitura = NovoEscopo();
		var consulta = leitura.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>();

		var casos = await consulta.ListarComEtapaVencidaSemAvisoAsync(new DateOnly(2027, 3, 10), 100);

		casos.Select(c => c.Id).Should().Contain(vencido.Id);
		casos.Select(c => c.Id).Should().NotContain([avisado.Id, emDia.Id]);
		casos.Single(c => c.Id == vencido.Id).Etapas.Should().HaveCount(2);

		// No dia do vencimento a etapa ainda não está atrasada.
		var noDia = await consulta.ListarComEtapaVencidaSemAvisoAsync(new DateOnly(2027, 3, 3), 100);
		noDia.Select(c => c.Id).Should().NotContain(vencido.Id);

		(await consulta.ListarComEtapaVencidaSemAvisoAsync(new DateOnly(2027, 3, 10), 1)).Should().HaveCountLessThanOrEqualTo(1);
	}

	[Fact]
	public async Task ListarAbertosPor_TrazEmAndamentoETerminadosHaMenosDeTrintaDias()
	{
		var a = await CriarSetorAsync();
		var b = await CriarSetorAsync();
		var modelo = await GravarModeloAsync(a, b);
		var pessoa = new Autor(Guid.NewGuid(), "Pessoa Teste");
		var outra = new Autor(Guid.NewGuid(), "Outra Teste");

		var emAndamento = await AbrirCasoAsync(modelo, a, b, pessoa, Agora);
		var cancelado = await AbrirCasoAsync(modelo, a, b, pessoa, Agora);
		var cancelado40 = await AbrirCasoAsync(modelo, a, b, pessoa, Agora);
		await AbrirCasoAsync(modelo, a, b, outra, Agora);

		var hoje = Agora.AddDays(60);
		await Cancelar(cancelado.Id, hoje.AddDays(-5));
		await Cancelar(cancelado40.Id, hoje.AddDays(-40));

		await using var leitura = NovoEscopo();
		var lidos = await leitura.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>()
			.ListarAbertosPorAsync(pessoa.UsuarioId, hoje);

		lidos.Select(c => c.Id).Should().BeEquivalentTo([emAndamento.Id, cancelado.Id]);

		async Task Cancelar(Guid id, DateTimeOffset quando)
		{
			await using var escrita = NovoEscopo();
			var repositorio = escrita.ServiceProvider.GetRequiredService<ICasoDeProcessoRepository>();
			var carregado = await repositorio.GetAsync(id);
			carregado!.Cancelar("Desistência", pessoa, quando);
			await repositorio.SaveChangesAsync();
		}
	}

	[Fact]
	public async Task NomeEmUso_IgnoraMaiusculas_SoNoMesmoSetor()
	{
		var a = await CriarSetorAsync();
		var b = await CriarSetorAsync();
		var modelo = await GravarModeloAsync(a, b, "Compras Internas");

		await using var leitura = NovoEscopo();
		var repositorio = leitura.ServiceProvider.GetRequiredService<IModeloDeProcessoRepository>();

		(await repositorio.NomeEmUsoAsync(a.Id, "compras internas", null)).Should().BeTrue();
		(await repositorio.NomeEmUsoAsync(a.Id, "COMPRAS INTERNAS", null)).Should().BeTrue();
		(await repositorio.NomeEmUsoAsync(a.Id, "Compras Internas", modelo.Id)).Should().BeFalse();
		(await repositorio.NomeEmUsoAsync(a.Id, "Outro nome", null)).Should().BeFalse();
		(await repositorio.NomeEmUsoAsync(b.Id, "Compras Internas", null)).Should().BeFalse();
	}

	[Fact]
	public async Task TemCaso_SoComCasoAberto_ERemoverApagaOModeloComEtapas()
	{
		var a = await CriarSetorAsync();
		var b = await CriarSetorAsync();
		var comCaso = await GravarModeloAsync(a, b);
		var semCaso = await GravarModeloAsync(a, b);
		await AbrirCasoAsync(comCaso, a, b);

		await using (var escrita = NovoEscopo())
		{
			var repositorio = escrita.ServiceProvider.GetRequiredService<IModeloDeProcessoRepository>();
			(await repositorio.TemCasoAsync(comCaso.Id)).Should().BeTrue();
			(await repositorio.TemCasoAsync(semCaso.Id)).Should().BeFalse();

			repositorio.Remover((await repositorio.GetAsync(semCaso.Id))!);
			await repositorio.SaveChangesAsync();
		}

		await using var leitura = NovoEscopo();
		var consulta = leitura.ServiceProvider.GetRequiredService<IModeloDeProcessoRepository>();
		(await consulta.GetAsync(semCaso.Id)).Should().BeNull();
		(await consulta.ListarDoSetorAsync(a.Id)).Select(m => m.Id).Should().Contain(comCaso.Id).And.NotContain(semCaso.Id);
		(await consulta.ListarAtivosAsync()).Select(m => m.Id).Should().Contain(comCaso.Id);
	}
}
