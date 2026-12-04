using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Secco.Intranet.Application.Acesso;
using Secco.Intranet.Application.Bibliotecas;
using Secco.Intranet.Application.Diretorio;
using Secco.Intranet.Application.Documentos;
using Secco.Intranet.Application.Inventario;
using Secco.Intranet.Application.Links;
using Secco.Intranet.Application.Menu;
using Secco.Intranet.Application.Publicacoes;
using Secco.Intranet.Application.Votacoes;
using Secco.Intranet.Application.Setores;
using Secco.Intranet.Application.Processos;
using Secco.Intranet.Application.Salas;
using Secco.Intranet.Application.Vencimentos;

namespace Secco.Intranet.Application;

/// <summary>Composição de DI da camada de aplicação.</summary>
public static class IntranetApplicationExtensions
{
	/// <summary>
	/// Registra os casos de uso. As options são registradas pela Infrastructure
	/// (bind lazy da configuração) — a Application não conhece configuração.
	/// </summary>
	/// <param name="services">Coleção de serviços da aplicação.</param>
	public static IServiceCollection AddIntranetApplication(this IServiceCollection services)
	{
		ArgumentNullException.ThrowIfNull(services);

		services.AddScoped<CreateSetorHandler>();
		services.AddScoped<EditarSetorHandler>();
		services.AddScoped<ObterRecursosDoSetorHandler>();
		services.AddScoped<DefinirRecursosDoSetorHandler>();
		services.AddScoped<GetSetorByIdHandler>();
		services.AddScoped<GetSetorBySlugHandler>();
		services.AddScoped<SearchSetoresHandler>();

		services.AddScoped<CriarBibliotecaHandler>();
		services.AddScoped<EditarBibliotecaHandler>();
		services.AddScoped<ListarBibliotecasHandler>();
		services.AddScoped<ObterBibliotecaPorSlugHandler>();

		services.AddScoped<ResolvedorDeDono>();
		services.AddScoped<PublicarDocumentoHandler>();
		services.AddScoped<CriarGrupoDeDocumentosHandler>();
		services.AddScoped<ListarDocumentosHandler>();
		services.AddScoped<BaixarDocumentoHandler>();
		services.AddScoped<ArquivarDocumentoHandler>();
		services.AddScoped<ObterDocumentoParaEdicaoHandler>();
		services.AddScoped<EditarDocumentoHandler>();
		services.AddScoped<MoverDocumentoHandler>();

		services.AddScoped<ListarMuralHandler>();
		services.AddScoped<ObterPublicacaoHandler>();
		services.AddScoped<ObterImagemDaPublicacaoHandler>();
		services.AddScoped<ObterImagemNoTextoHandler>();
		services.AddScoped<PublicarPublicacaoHandler>();
		services.AddScoped<EditarPublicacaoHandler>();
		services.AddScoped<ArquivarPublicacaoHandler>();
		services.AddScoped<ListarPublicacoesDoSetorHandler>();

		services.AddScoped<VotarHandler>();
		services.AddScoped<EncerrarVotacaoHandler>();
		services.AddScoped<MudarPrazoDaVotacaoHandler>();
		services.AddScoped<ObterResultadoDaVotacaoHandler>();
		services.AddScoped<MontarVotacoesDoMuralHandler>();

		services.AddScoped<CriarItemInventarioHandler>();
		services.AddScoped<EditarItemInventarioHandler>();
		services.AddScoped<MudarStatusItemInventarioHandler>();
		services.AddScoped<SearchItensInventarioHandler>();
		services.AddScoped<GetItemInventarioByIdHandler>();

		services.AddScoped<ListarPerfisHandler>();
		services.AddScoped<ObterPerfilHandler>();
		services.AddScoped<ListarUsuariosHandler>();
		services.AddScoped<ObterUsuarioHandler>();
		services.AddScoped<IniciarPreVisualizacaoHandler>();
		services.AddScoped<EncerrarPreVisualizacaoHandler>();
		services.AddScoped<CriarPerfilHandler>();
		services.AddScoped<ExcluirPerfilHandler>();
		services.AddScoped<AtribuirPerfilHandler>();
		services.AddScoped<RetirarPerfilHandler>();
		services.AddScoped<DesativarUsuarioHandler>();
		services.AddScoped<ReativarUsuarioHandler>();
		services.AddScoped<EncerrarSessoesHandler>();
		services.AddScoped<EditarPermissoesDoPerfilHandler>();
		services.AddScoped<ReconciliarPermissoesHandler>();

		services.AddScoped<CriarItemMenuHandler>();
		services.AddScoped<AtivarDesativarItemMenuHandler>();
		services.AddScoped<DefinirNivelDeAcessoItemMenuHandler>();
		services.AddScoped<ExcluirItemMenuHandler>();
		services.AddScoped<MoverItemMenuHandler>();
		services.AddScoped<ObterArvoreDeMenuHandler>();
		services.AddScoped<ReconciliarItensDeMenuHandler>();
		services.AddScoped<ResolverCaminhoDeMenuHandler>();
		services.AddScoped<ObterPosicoesDoMenuHandler>();
		services.AddScoped<MoverPosicaoNoMenuHandler>();
		services.AddScoped<RestaurarOrdemDoMenuHandler>();
		services.AddScoped<ListarArvoresDosSetoresHandler>();
		services.AddScoped<ListarLinksDoMenuPrincipalHandler>();
		services.AddScoped<CriarLinkDoMenuPrincipalHandler>();
		services.AddScoped<EditarLinkDoMenuPrincipalHandler>();
		services.AddScoped<ExcluirLinkDoMenuPrincipalHandler>();
		services.AddScoped<ListarLinksDoSetorHandler>();
		services.AddScoped<CriarGrupoDeLinksHandler>();
		services.AddScoped<CriarLinkHandler>();
		services.AddScoped<EditarLinkHandler>();
		services.AddScoped<MoverLinkHandler>();
		services.AddScoped<ExcluirLinkHandler>();

		services.AddScoped<ListarPessoasHandler>();
		services.AddScoped<ObterPessoaHandler>();
		services.AddScoped<EditarContatoHandler>();
		services.AddScoped<EditarDadosFuncionaisHandler>();
		services.AddScoped<ObterPessoaParaEdicaoHandler>();
		services.AddScoped<ListarDepartamentosSemSetorHandler>();
		services.AddScoped<MontarOrganogramaHandler>();
		services.AddScoped<ImportarDiretorioHandler>();
		services.AddScoped<FotoDoColaboradorHandler>();

		// "Hoje" do produto é a data no fuso configurado; o relógio é singleton porque o fuso é resolvido uma vez.
		services.TryAddSingleton(TimeProvider.System);
		services.AddSingleton<RelogioDeVencimentos>();
		services.AddScoped<CriarVencimentoHandler>();
		services.AddScoped<EditarVencimentoHandler>();
		services.AddScoped<RenovarVencimentoHandler>();
		services.AddScoped<EncerrarVencimentoHandler>();
		services.AddScoped<ReativarVencimentoHandler>();
		services.AddScoped<ListarVencimentosDoSetorHandler>();
		services.AddScoped<ObterVencimentoHandler>();
		services.AddScoped<ListarResponsaveisPossiveisHandler>();
		services.AddScoped<ProcessarAvisosDeVencimentoHandler>();

		services.AddScoped<CriarModeloHandler>();
		services.AddScoped<EditarModeloHandler>();
		services.AddScoped<AtivarModeloHandler>();
		services.AddScoped<ExcluirModeloHandler>();
		services.AddScoped<SalvarEtapaDoModeloHandler>();
		services.AddScoped<MoverEtapaDoModeloHandler>();
		services.AddScoped<ExcluirEtapaDoModeloHandler>();
		services.AddScoped<ListarModelosDoSetorHandler>();
		services.AddScoped<ObterModeloHandler>();

		services.AddSingleton<RelogioDeProcessos>();
		services.AddScoped<IAvisosDeProcesso, AvisosDeProcesso>();
		services.AddScoped<ProcessarPrazosVencidosHandler>();
		services.AddScoped<AbrirCasoHandler>();
		services.AddScoped<MarcarItemHandler>();
		services.AddScoped<ConcluirEtapaHandler>();
		services.AddScoped<CancelarCasoHandler>();
		services.AddScoped<ComentarCasoHandler>();
		services.AddScoped<ObterCasoHandler>();
		services.AddScoped<BaixarAnexoHandler>();
		services.AddScoped<ListarPainelDeProcessosHandler>();
		services.AddScoped<ContarPendenciasHandler>();

		services.AddScoped<CriarSalaHandler>();
		services.AddScoped<EditarSalaHandler>();
		services.AddScoped<ExcluirSalaHandler>();
		services.AddScoped<ListarSalasHandler>();
		services.AddScoped<ObterSalaHandler>();

		services.AddSingleton<RelogioDeSalas>();
		services.TryAddSingleton<IEspelhamentoLigado, EspelhamentoDesligado>();
		services.AddScoped<ReservarSalaHandler>();
		services.AddScoped<AlterarReservaHandler>();
		services.AddScoped<CancelarReservaHandler>();
		services.AddScoped<ObterReservaHandler>();
		services.AddScoped<ListarOcupacaoDoDiaHandler>();
		services.AddScoped<ListarMinhasReservasHandler>();
		services.AddScoped<ListarConvidadosPossiveisHandler>();
		services.AddScoped<TentarEspelharDeNovoHandler>();

		return services;
	}
}
