using Microsoft.EntityFrameworkCore;
using Secco.Intranet.Domain.Acesso;
using Secco.Intranet.Domain.Bibliotecas;
using Secco.Intranet.Domain.Diretorio;
using Secco.Intranet.Domain.Documentos;
using Secco.Intranet.Domain.Inventario;
using Secco.Intranet.Domain.Menu;
using Secco.Intranet.Domain.Processos;
using Secco.Intranet.Domain.Publicacoes;
using Secco.Intranet.Domain.Salas;
using Secco.Intranet.Domain.Setores;
using Secco.Intranet.Domain.Votacoes;
using Secco.Intranet.Domain.Vencimentos;
using Secco.SDK.EntityFrameworkCore;

namespace Secco.Intranet.Infrastructure.Contexts;

/// <summary>
/// Contexto de dados sobre o banco do tenant atual (ADR-0005) — a connection string vem
/// do <c>ITenantConnectionFactory</c> a cada requisição. Herda de <see cref="SeccoDbContext"/>:
/// nomenclatura da ADR-0017 aplicada por convention — ninguém digita nomes de coluna.
/// </summary>
public sealed class IntranetDbContext(DbContextOptions<IntranetDbContext> options)
	: SeccoDbContext(options)
{
	/// <summary>Setores/departamentos (tabela <c>tb_setores</c>).</summary>
	public DbSet<Setor> Setores => Set<Setor>();

	/// <summary>Bibliotecas de documentos, sem setor dono (tabela <c>tb_bibliotecas</c>).</summary>
	public DbSet<Biblioteca> Bibliotecas => Set<Biblioteca>();

	/// <summary>Documentos publicados por setor ou biblioteca (tabela <c>tb_documentos</c>).</summary>
	public DbSet<Documento> Documentos => Set<Documento>();

	/// <summary>Publicações do mural (tabela <c>tb_publicacoes</c>).</summary>
	public DbSet<Publicacao> Publicacoes => Set<Publicacao>();

	/// <summary>Imagens inseridas no texto das publicações (tabela <c>tb_imagens_no_texto</c>).</summary>
	public DbSet<ImagemNoTexto> ImagensNoTexto => Set<ImagemNoTexto>();

	/// <summary>Itens de inventário, sem setor dono (tabela <c>tb_itens_inventario</c>).</summary>
	public DbSet<ItemInventario> ItensInventario => Set<ItemInventario>();

	/// <summary>Perfis complementares de colaborador (tabela <c>tb_perfis_colaboradores</c>).</summary>
	public DbSet<PerfilColaborador> PerfisColaboradores => Set<PerfilColaborador>();

	/// <summary>Árvore de itens de menu da página de cada setor.</summary>
	public DbSet<ItemMenu> ItensMenu => Set<ItemMenu>();

	/// <summary>Posições salvas do menu principal por tenant (tabela <c>tb_posicoes_menu</c>).</summary>
	public DbSet<PosicaoMenu> PosicoesMenu => Set<PosicaoMenu>();

	/// <summary>Pré-visualizações por perfis em andamento (tabela <c>tb_pre_visualizacoes</c>).</summary>
	public DbSet<PreVisualizacao> PreVisualizacoes => Set<PreVisualizacao>();

	/// <summary>Links que o administrador põe no menu principal.</summary>
	public DbSet<LinkDoMenuPrincipal> LinksDoMenuPrincipal => Set<LinkDoMenuPrincipal>();

	/// <summary>Itens com data de vencimento por setor (tabela <c>tb_itens_vencimento</c>).</summary>
	public DbSet<ItemVencimento> ItensVencimento => Set<ItemVencimento>();

	/// <summary>Histórico de renovações dos itens de vencimento.</summary>
	public DbSet<RenovacaoDeVencimento> RenovacoesDeVencimento => Set<RenovacaoDeVencimento>();

	/// <summary>Marcos de aviso já tratados por item e ciclo.</summary>
	public DbSet<AvisoDeVencimentoEnviado> AvisosDeVencimentoEnviados => Set<AvisoDeVencimentoEnviado>();

	/// <summary>Salas de reunião reserváveis (tabela <c>tb_salas</c>).</summary>
	public DbSet<Sala> Salas => Set<Sala>();

	/// <summary>Reservas de sala (tabela <c>tb_reservas</c>).</summary>
	public DbSet<Reserva> Reservas => Set<Reserva>();

	/// <summary>Convidados das reservas.</summary>
	public DbSet<ConvidadoDaReserva> ConvidadosDasReservas => Set<ConvidadoDaReserva>();

	/// <summary>Eventos da agenda externa que ainda precisam ser excluídos.</summary>
	public DbSet<ExclusaoDeEventoPendente> ExclusoesDeEventoPendentes => Set<ExclusaoDeEventoPendente>();

	/// <summary>Modelos de processo por setor (tabela <c>tb_modelos_de_processo</c>).</summary>
	public DbSet<ModeloDeProcesso> ModelosDeProcesso => Set<ModeloDeProcesso>();

	/// <summary>Etapas dos modelos de processo.</summary>
	public DbSet<EtapaDoModelo> EtapasDoModelo => Set<EtapaDoModelo>();

	/// <summary>Casos de processo abertos a partir de um modelo.</summary>
	public DbSet<CasoDeProcesso> CasosDeProcesso => Set<CasoDeProcesso>();

	/// <summary>Etapas copiadas do modelo para cada caso.</summary>
	public DbSet<EtapaDoCaso> EtapasDoCaso => Set<EtapaDoCaso>();

	/// <summary>Itens de verificação das etapas dos casos.</summary>
	public DbSet<ItemDaEtapa> ItensDasEtapas => Set<ItemDaEtapa>();

	/// <summary>Comentários dos casos.</summary>
	public DbSet<ComentarioDoCaso> ComentariosDosCasos => Set<ComentarioDoCaso>();

	/// <summary>Anexos dos casos.</summary>
	public DbSet<AnexoDoCaso> AnexosDosCasos => Set<AnexoDoCaso>();

	/// <summary>Votações ligadas a publicações.</summary>
	public DbSet<Votacao> Votacoes => Set<Votacao>();

	/// <summary>Opções das votações.</summary>
	public DbSet<OpcaoDaVotacao> OpcoesDasVotacoes => Set<OpcaoDaVotacao>();

	/// <summary>Quem votou em cada votação, sem dizer em quê.</summary>
	public DbSet<ParticipacaoNaVotacao> ParticipacoesNasVotacoes => Set<ParticipacaoNaVotacao>();

	/// <summary>Votos nominais das votações abertas.</summary>
	public DbSet<VotoAberto> VotosAbertos => Set<VotoAberto>();

	/// <inheritdoc />
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);

		modelBuilder.ApplyConfigurationsFromAssembly(typeof(IntranetDbContext).Assembly);
	}
}
