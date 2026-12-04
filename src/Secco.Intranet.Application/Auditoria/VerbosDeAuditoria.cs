namespace Secco.Intranet.Application.Auditoria;

/// <summary>
/// Verbos canônicos da trilha. Constantes, e não texto solto no handler: o verbo é o que
/// alguém vai filtrar daqui a um ano, e um erro de digitação some da busca sem avisar.
/// </summary>
public static class VerbosDeAuditoria
{
	/// <summary>Publicação criada.</summary>
	public const string MuralPublicar = "mural.publicar";

	/// <summary>Conteúdo, agendamento, visibilidade ou prioridade alterados.</summary>
	public const string MuralEditar = "mural.editar";

	/// <summary>Publicação tirada de circulação.</summary>
	public const string MuralArquivar = "mural.arquivar";

	/// <summary>Arquivo enviado.</summary>
	public const string DocumentoPublicar = "documento.publicar";

	/// <summary>Grupo de documentos criado.</summary>
	public const string DocumentoGrupoCriar = "documento.grupo-criar";

	/// <summary>Documento movido na lista do setor (subir, descer, recuar ou desrecuar).</summary>
	public const string DocumentoMover = "documento.mover";

	/// <summary>Metadados, visibilidade ou arquivo de um documento alterados.</summary>
	public const string DocumentoEditar = "documento.editar";

	/// <summary>Documento tirado de circulação.</summary>
	public const string DocumentoArquivar = "documento.arquivar";

	/// <summary>Setor criado — provisiona as Roles no SecureGate (ADR-0001).</summary>
	public const string SetorCriar = "setor.criar";

	/// <summary>Nome ou ícone do setor alterados.</summary>
	public const string SetorEditar = "setor.editar";

	/// <summary>Setor passou a inativo — muda quem enxerga o quê.</summary>
	public const string SetorDesativar = "setor.desativar";

	/// <summary>Setor voltou a ativo.</summary>
	public const string SetorReativar = "setor.reativar";

	/// <summary>Biblioteca de documentos criada.</summary>
	public const string BibliotecaCriar = "biblioteca.criar";

	/// <summary>Nome ou ícone da biblioteca alterados.</summary>
	public const string BibliotecaEditar = "biblioteca.editar";

	/// <summary>Biblioteca passou a inativa — some para quem lê.</summary>
	public const string BibliotecaDesativar = "biblioteca.desativar";

	/// <summary>Biblioteca voltou a ativa.</summary>
	public const string BibliotecaReativar = "biblioteca.reativar";

	/// <summary>Item criado na árvore de menu de um setor.</summary>
	public const string MenuItemCriar = "menu.item-criar";

	/// <summary>Item da árvore reativado.</summary>
	public const string MenuItemAtivar = "menu.item-ativar";

	/// <summary>Item da árvore desativado — tira o item (e o recurso, se for Documentos/Avisos) do ar.</summary>
	public const string MenuItemDesativar = "menu.item-desativar";

	/// <summary>Nome, endereço, grupo ou modo de abertura de um item da árvore alterados.</summary>
	public const string MenuItemEditar = "menu.item-editar";

	/// <summary>Item trocou de posição com um irmão.</summary>
	public const string MenuItemMover = "menu.item-mover";

	/// <summary>Item da árvore mudou de nível de acesso — muda quem o vê no menu.</summary>
	public const string MenuItemDefinirNivel = "menu.item-definir-nivel";

	/// <summary>Item personalizado excluído — irreversível.</summary>
	public const string MenuItemExcluir = "menu.item-excluir";

	/// <summary>Link do menu principal criado.</summary>
	public const string MenuLinkCriar = "menu.link-criar";

	/// <summary>Rótulo, URL, ícone ou modo de abertura de um link do menu principal alterados.</summary>
	public const string MenuLinkEditar = "menu.link-editar";

	/// <summary>Link do menu principal excluído — irreversível.</summary>
	public const string MenuLinkExcluir = "menu.link-excluir";

	/// <summary>Reconciliação em lote das árvores de menu dos setores antigos.</summary>
	public const string MenuReconciliar = "menu.reconciliar";

	/// <summary>Item do menu principal ou setor trocou de posição.</summary>
	public const string MenuOrdemMover = "menu.ordem-mover";

	/// <summary>Ordem de um grupo do menu devolvida ao padrão.</summary>
	public const string MenuOrdemRestaurar = "menu.ordem-restaurar";

	/// <summary>Item de inventário criado.</summary>
	public const string InventarioCriar = "inventario.criar";

	/// <summary>Campos descritivos do item alterados.</summary>
	public const string InventarioEditar = "inventario.editar";

	/// <summary>Item atribuído a um usuário.</summary>
	public const string InventarioAtribuir = "inventario.atribuir";

	/// <summary>Item baixado.</summary>
	public const string InventarioBaixar = "inventario.baixar";

	/// <summary>Perfil criado no SecureGate.</summary>
	public const string AcessoPerfilCriar = "acesso.perfil-criar";

	/// <summary>Perfil excluído.</summary>
	public const string AcessoPerfilExcluir = "acesso.perfil-excluir";

	/// <summary>Perfil atribuído a um usuário.</summary>
	public const string AcessoPerfilAtribuir = "acesso.perfil-atribuir";

	/// <summary>Perfil retirado de um usuário.</summary>
	public const string AcessoPerfilRetirar = "acesso.perfil-retirar";

	/// <summary>Conta de usuário desativada.</summary>
	public const string AcessoUsuarioDesativar = "acesso.usuario-desativar";

	/// <summary>Conta de usuário reativada.</summary>
	public const string AcessoUsuarioReativar = "acesso.usuario-reativar";

	/// <summary>Sessões de um usuário encerradas.</summary>
	public const string AcessoSessoesEncerrar = "acesso.sessoes-encerrar";

	/// <summary>Permissões de um perfil foram editadas.</summary>
	public const string AcessoPermissoesEditar = "acesso.perfil-permissoes-editar";

	/// <summary>Permissões de setores e do Diretório foram reconciliadas em lote.</summary>
	public const string AcessoPermissoesReconciliar = "acesso.permissoes-reconciliar";

	/// <summary>Pré-visualização da intranet com os perfis de outra conta iniciada.</summary>
	public const string AcessoPreVisualizacaoIniciar = "acesso.pre-visualizacao-iniciar";

	/// <summary>Pré-visualização encerrada, por saída ou por expiração.</summary>
	public const string AcessoPreVisualizacaoEncerrar = "acesso.pre-visualizacao-encerrar";

	/// <summary>Contato (nome, ramal, sobre) alterado.</summary>
	public const string DiretorioPerfilEditar = "diretorio.perfil-editar";

	/// <summary>Dados funcionais (cargo, setor, gestor) alterados.</summary>
	public const string DiretorioDadosFuncionaisEditar = "diretorio.dados-funcionais-editar";

	/// <summary>Foto do colaborador definida ou trocada.</summary>
	public const string DiretorioFotoDefinir = "diretorio.foto-definir";

	/// <summary>Foto do colaborador removida.</summary>
	public const string DiretorioFotoRemover = "diretorio.foto-remover";

	/// <summary>Importação CSV aplicada.</summary>
	public const string DiretorioImportar = "diretorio.importar";

	/// <summary>Vencimento criado.</summary>
	public const string VencimentoCriar = "vencimento.criar";

	/// <summary>Dados do vencimento alterados.</summary>
	public const string VencimentoEditar = "vencimento.editar";

	/// <summary>Vencimento renovado para uma data posterior.</summary>
	public const string VencimentoRenovar = "vencimento.renovar";

	/// <summary>Vencimento encerrado.</summary>
	public const string VencimentoEncerrar = "vencimento.encerrar";

	/// <summary>Vencimento encerrado voltou a ser acompanhado.</summary>
	public const string VencimentoReativar = "vencimento.reativar";

	/// <summary>Sala de reunião criada.</summary>
	public const string SalaCriar = "sala.criar";

	/// <summary>Dados ou situação (ativa ou não) da sala alterados.</summary>
	public const string SalaEditar = "sala.editar";

	/// <summary>Sala excluída, com as reservas passadas dela.</summary>
	public const string SalaExcluir = "sala.excluir";

	/// <summary>Reserva de sala criada.</summary>
	public const string ReservaCriar = "reserva.criar";

	/// <summary>Reserva de sala alterada (horário, sala, título ou convidados).</summary>
	public const string ReservaAlterar = "reserva.alterar";

	/// <summary>Reserva de sala cancelada.</summary>
	public const string ReservaCancelar = "reserva.cancelar";

	/// <summary>Modelo de processo criado.</summary>
	public const string ProcessoModeloCriar = "processo-modelo.criar";

	/// <summary>Modelo de processo alterado (dados, situação ou etapas).</summary>
	public const string ProcessoModeloEditar = "processo-modelo.editar";

	/// <summary>Modelo de processo excluído.</summary>
	public const string ProcessoModeloExcluir = "processo-modelo.excluir";

	/// <summary>Caso de processo aberto.</summary>
	public const string ProcessoCasoAbrir = "processo-caso.abrir";

	/// <summary>Etapa de um caso de processo concluída.</summary>
	public const string ProcessoCasoConcluirEtapa = "processo-caso.concluir-etapa";

	/// <summary>Caso de processo cancelado.</summary>
	public const string ProcessoCasoCancelar = "processo-caso.cancelar";

	/// <summary>Comentário feito num caso de processo.</summary>
	public const string ProcessoCasoComentar = "processo-caso.comentar";

	/// <summary>
	/// Listagem exportada em Excel ou PDF, registrada antes do envio (ADR-0013). Um verbo só para
	/// todo relatório: o <c>RecursoId</c> diz qual foi.
	/// </summary>
	public const string ExportacaoGerar = "exportacao.gerar";

	/// <summary>Voto dado ou trocado. A trilha guarda só a votação: nunca a opção escolhida.</summary>
	public const string VotacaoVotar = "votacao.votar";

	/// <summary>Votação encerrada à mão.</summary>
	public const string VotacaoEncerrar = "votacao.encerrar";

	/// <summary>Prazo da votação alterado.</summary>
	public const string VotacaoPrazo = "votacao.prazo";
}

/// <summary>Tipos de recurso da trilha.</summary>
public static class RecursosDeAuditoria
{
	/// <summary>Publicação do mural.</summary>
	public const string Publicacao = "publicacao";

	/// <summary>Votação de uma publicação.</summary>
	public const string Votacao = "votacao";

	/// <summary>Documento de setor.</summary>
	public const string Documento = "documento";

	/// <summary>Setor.</summary>
	public const string Setor = "setor";

	/// <summary>Biblioteca de documentos.</summary>
	public const string Biblioteca = "biblioteca";

	/// <summary>Item da árvore de menu de um setor.</summary>
	public const string Menu = "menu";

	/// <summary>Item de inventário.</summary>
	public const string Inventario = "inventario";

	/// <summary>Perfil ou usuário do SecureGate, na gestão de acesso.</summary>
	public const string Acesso = "acesso";

	/// <summary>Perfil de colaborador no Diretório.</summary>
	public const string Diretorio = "diretorio";

	/// <summary>Item de vencimento de um setor.</summary>
	public const string Vencimento = "vencimento";

	/// <summary>Sala de reunião.</summary>
	public const string Sala = "sala";

	/// <summary>Reserva de sala.</summary>
	public const string Reserva = "reserva";

	/// <summary>Modelo de processo de um setor.</summary>
	public const string ProcessoModelo = "processo-modelo";

	/// <summary>Caso de um processo.</summary>
	public const string ProcessoCaso = "processo-caso";

	/// <summary>Exportação de uma listagem; o <c>RecursoId</c> é a chave do relatório.</summary>
	public const string Exportacao = "exportacao";
}
