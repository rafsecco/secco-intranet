using Secco.SharedKernel.Results;

namespace Secco.Intranet.Application;

/// <summary>Erros de negócio do produto (ADR-0004): códigos estáveis <c>Intranet.*</c>.</summary>
public static class IntranetErrors
{
	/// <summary>Erros da trilha de auditoria obrigatória.</summary>
	public static class Auditoria
	{
		/// <summary>
		/// A trilha obrigatória não registrou a ação, e por isso ela não acontece (ADR-0013).
		/// Mensagem sem detalhe interno (ADR-0020).
		/// </summary>
		public static readonly Error TrilhaIndisponivel =
			Error.Failure(
				"Intranet.Auditoria.TrilhaIndisponivel",
				"Não foi possível exportar agora. Tente de novo em alguns minutos.");
	}

	/// <summary>Erros do recurso Biblioteca de documentos.</summary>
	public static class Bibliotecas
	{
		/// <summary>Registro não encontrado, inativo ou fora do alcance do usuário (404 indistinto, ADR-0005).</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Biblioteca.NotFound", "Biblioteca não encontrada.");

		/// <summary>Nome ausente ou vazio.</summary>
		public static readonly Error NomeRequired =
			Error.Validation("Intranet.Biblioteca.NomeRequired", "O nome é obrigatório.");

		/// <summary>Nome acima do limite configurado.</summary>
		public static Error NomeTooLong(int limit) =>
			Error.Validation("Intranet.Biblioteca.NomeTooLong", $"O nome excede o limite de {limit} caracteres.");

		/// <summary>Slug ausente ou vazio.</summary>
		public static readonly Error SlugRequired =
			Error.Validation("Intranet.Biblioteca.SlugRequired", "O slug é obrigatório.");

		/// <summary>Slug fora do formato: de 1 a 53 caracteres entre a-z, 0-9 e hífen.</summary>
		public static readonly Error SlugInvalido =
			Error.Validation(
				"Intranet.Biblioteca.SlugInvalido",
				"O slug deve ter de 1 a 53 caracteres, só com letras minúsculas, números e hífen.");

		/// <summary>Já existe uma biblioteca com esse slug no tenant atual.</summary>
		public static Error SlugAlreadyExists(string slug) =>
			Error.Conflict("Intranet.Biblioteca.SlugAlreadyExists", $"Já existe uma biblioteca com o slug '{slug}'.");

		/// <summary>Slug que colide com uma rota fixa de <c>/bibliotecas</c>.</summary>
		public static Error SlugReservado(string slug) =>
			Error.Validation("Intranet.Biblioteca.SlugReservado", $"O slug '{slug}' é usado pelo próprio sistema. Escolha outro.");

		/// <summary>Ícone fora do formato do Bootstrap Icons.</summary>
		public static readonly Error IconeInvalido =
			Error.Validation(
				"Intranet.Biblioteca.IconeInvalido",
				"O ícone precisa ser uma classe do Bootstrap Icons, como 'bi-journal-text'.");
	}

	/// <summary>Erros do recurso Setor.</summary>
	public static class Setores
	{
		/// <summary>Nome ausente ou vazio.</summary>
		public static readonly Error NomeRequired =
			Error.Validation("Intranet.Setor.NomeRequired", "O nome é obrigatório.");

		/// <summary>Nome acima do limite configurado.</summary>
		public static Error NomeTooLong(int limit) =>
			Error.Validation("Intranet.Setor.NomeTooLong", $"O nome excede o limite de {limit} caracteres.");

		/// <summary>Slug ausente ou vazio.</summary>
		public static readonly Error SlugRequired =
			Error.Validation("Intranet.Setor.SlugRequired", "O slug é obrigatório.");

		/// <summary>Já existe um setor com esse slug no tenant atual.</summary>
		public static Error SlugAlreadyExists(string slug) =>
			Error.Conflict("Intranet.Setor.SlugAlreadyExists", $"Já existe um setor com o slug '{slug}'.");

		/// <summary>Slug que colide com uma rota do produto (o setor mora na raiz da URL).</summary>
		public static Error SlugReservado(string slug) =>
			Error.Validation("Intranet.Setor.SlugReservado", $"O slug '{slug}' é usado pelo próprio sistema. Escolha outro.");

		/// <summary>Tentativa de desativar um setor fixo do sistema.</summary>
		public static readonly Error FixoNaoDesativa =
			Error.Validation(
				"Intranet.Setor.FixoNaoDesativa",
				"Um setor fixo do sistema não pode ser desativado.");

		/// <summary>Ícone fora do formato do Bootstrap Icons.</summary>
		public static readonly Error IconeInvalido =
			Error.Validation(
				"Intranet.Setor.IconeInvalido",
				"O ícone precisa ser uma classe do Bootstrap Icons, como 'bi-cash-coin'.");

		/// <summary>Registro não encontrado no banco do tenant atual.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Setor.NotFound", "Setor não encontrado.");

		/// <summary>
		/// Falha ao provisionar as Roles <c>{slug}-admin</c>/<c>{slug}-user</c> do setor no
		/// SecureGate (ADR-0001). Mensagem sem detalhe interno (ADR-0020).
		/// </summary>
		public static readonly Error AccessProvisioningUnavailable =
			Error.Failure(
				"Intranet.Setor.AccessProvisioningUnavailable",
				"Não foi possível provisionar o acesso do setor no momento. Tente novamente em instantes.");
	}

	/// <summary>Erros do recurso Documento.</summary>
	public static class Documentos
	{
		/// <summary>Título ausente ou vazio.</summary>
		public static readonly Error TituloRequired =
			Error.Validation("Intranet.Documento.TituloRequired", "O título é obrigatório.");

		/// <summary>Título acima do limite configurado.</summary>
		public static Error TituloTooLong(int limit) =>
			Error.Validation("Intranet.Documento.TituloTooLong", $"O título excede o limite de {limit} caracteres.");

		/// <summary>Descrição acima do limite configurado.</summary>
		public static Error DescricaoTooLong(int limit) =>
			Error.Validation("Intranet.Documento.DescricaoTooLong", $"A descrição excede o limite de {limit} caracteres.");

		/// <summary>Tentativa de anexar arquivo a um grupo.</summary>
		public static readonly Error ArquivoEmGrupo =
			Error.Validation("Intranet.Documento.ArquivoEmGrupo", "Um grupo não tem arquivo.");

		/// <summary>Nenhum arquivo enviado, ou arquivo sem conteúdo.</summary>
		public static readonly Error ArquivoRequired =
			Error.Validation("Intranet.Documento.ArquivoRequired", "Escolha um arquivo para publicar.");

		/// <summary>Arquivo acima do tamanho máximo aceito.</summary>
		public static Error ArquivoMuitoGrande(long limiteBytes) =>
			Error.Validation(
				"Intranet.Documento.ArquivoMuitoGrande",
				$"O arquivo excede o tamanho máximo de {limiteBytes / (1024 * 1024)} MB.");

		/// <summary>
		/// Extensão fora da lista aceita, ou conteúdo que não corresponde à extensão — os dois
		/// casos compartilham a mensagem de propósito: distinguir ajudaria a sondar o validador.
		/// </summary>
		public static readonly Error ArquivoNaoAceito =
			Error.Validation(
				"Intranet.Documento.ArquivoNaoAceito",
				"Tipo de arquivo não aceito, ou o conteúdo não corresponde à extensão.");

		/// <summary>O item escolhido como pai não existe, está arquivado, é de outro setor ou não é da raiz.</summary>
		public static readonly Error ParentInvalido =
			Error.Validation(
				"Intranet.Documento.ParentInvalido",
				"O item escolhido em \"Abaixo de\" não está mais disponível. Escolha outro.");

		/// <summary>O movimento pedido fere a hierarquia ou a posição do item (ex.: subir o primeiro).</summary>
		public static readonly Error MovimentoInvalido =
			Error.Validation("Intranet.Documento.MovimentoInvalido", "Não foi possível mover este item.");

		/// <summary>Arquivar um item que ainda tem documentos ativos abaixo dele.</summary>
		public static readonly Error ItemComFilhos =
			Error.Validation(
				"Intranet.Documento.ItemComFilhos",
				"Este item tem documentos abaixo dele. Mova ou arquive esses documentos primeiro.");

		/// <summary>Registro não encontrado no banco do tenant atual.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Documento.NotFound", "Documento não encontrado.");

		/// <summary>Falha ao gravar ou ler o conteúdo. Mensagem sem detalhe interno (ADR-0020).</summary>
		public static readonly Error ArmazenamentoIndisponivel =
			Error.Failure(
				"Intranet.Documento.ArmazenamentoIndisponivel",
				"Não foi possível acessar o arquivo no momento. Tente novamente em instantes.");
	}

	/// <summary>Erros do recurso Publicação.</summary>
	public static class Publicacoes
	{
		/// <summary>Título ausente ou vazio.</summary>
		public static readonly Error TituloRequired =
			Error.Validation("Intranet.Publicacao.TituloRequired", "O título é obrigatório.");

		/// <summary>Título acima do limite configurado.</summary>
		/// <param name="limit">Limite aplicado.</param>
		public static Error TituloTooLong(int limit) =>
			Error.Validation("Intranet.Publicacao.TituloTooLong", $"O título excede o limite de {limit} caracteres.");

		/// <summary>Corpo acima do limite da coluna.</summary>
		public static readonly Error CorpoTooLong =
			Error.Validation("Intranet.Publicacao.CorpoTooLong", "O corpo excede o limite de 20000 caracteres.");

		/// <summary>Tabela com células demais: a renderização completa cada linha até a largura do cabeçalho.</summary>
		public static readonly Error TabelaGrandeDemais =
			Error.Validation(
				"Intranet.Publicacao.TabelaGrandeDemais",
				"A tabela é grande demais: o limite é de 10000 células. Envie-a como imagem.");

		/// <summary>Imagem acima do limite de tamanho.</summary>
		public static readonly Error ImagemGrandeDemais =
			Error.Validation("Intranet.Publicacao.ImagemGrandeDemais", "A imagem passa de 10 MB.");

		/// <summary>Imagem em formato que o processamento não aceita.</summary>
		public static readonly Error ImagemFormatoNaoSuportado =
			Error.Validation("Intranet.Publicacao.ImagemFormatoNaoSuportado", "Envie a imagem em PNG, JPG ou WebP.");

		/// <summary>Imagem que não pôde ser decodificada.</summary>
		public static readonly Error ImagemInvalida =
			Error.Validation("Intranet.Publicacao.ImagemInvalida", "Não foi possível ler esta imagem.");

		/// <summary>Imagem do texto que chegou sem o arquivo.</summary>
		public static readonly Error ImagemNoTextoSemArquivo =
			Error.Validation(
				"Intranet.Publicacao.ImagemNoTextoSemArquivo",
				"Uma imagem do texto chegou sem o arquivo. Insira a imagem de novo.");

		/// <summary>Imagem do texto com destino que não pode ser usado.</summary>
		public static readonly Error ImagemNoTextoInvalida =
			Error.Validation(
				"Intranet.Publicacao.ImagemNoTextoInvalida",
				"O texto tem uma imagem que não pode ser usada: só imagens enviadas neste aviso ou endereços https.");

		/// <summary>Mais imagens no texto do que o limite.</summary>
		public static readonly Error ImagensNoTextoDemais =
			Error.Validation("Intranet.Publicacao.ImagensNoTextoDemais", "O texto passa de 10 imagens.");

		/// <summary>Descrição da imagem acima do limite.</summary>
		public static readonly Error ImagemDescricaoTooLong =
			Error.Validation("Intranet.Publicacao.ImagemDescricaoTooLong", "A descrição da imagem passa de 300 caracteres.");

		/// <summary>Expiração anterior ou igual à entrada no ar.</summary>
		public static readonly Error ExpiracaoInvalida =
			Error.Validation(
				"Intranet.Publicacao.ExpiracaoInvalida",
				"A data de expiração precisa ser posterior à data de entrada no ar.");

		/// <summary>
		/// Registro não encontrado, ou fora do alcance de quem pediu. Os dois casos
		/// compartilham o erro de propósito: distinguir revelaria a existência da publicação
		/// a quem não administra o setor.
		/// </summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Publicacao.NotFound", "Publicação não encontrada.");

		/// <summary>Visibilidade por setores escolhidos sem nenhum setor.</summary>
		public static readonly Error SetoresDoPublicoObrigatorios =
			Error.Validation(
				"Intranet.Publicacao.SetoresDoPublicoObrigatorios",
				"Escolha pelo menos um setor para o público.");

		/// <summary>Setor escolhido inexistente, inativo, repetido ou além do limite.</summary>
		public static readonly Error SetoresDoPublicoInvalidos =
			Error.Validation(
				"Intranet.Publicacao.SetoresDoPublicoInvalidos",
				"Algum setor escolhido para o público não existe ou está inativo.");

		/// <summary>Publicação do tipo Votação sem os dados da votação.</summary>
		public static readonly Error VotacaoSemOpcoes =
			Error.Validation(
				"Intranet.Publicacao.VotacaoSemOpcoes",
				"Uma votação exige opções: informe de 2 a 10.");

		/// <summary>Dados da votação recusados pelo domínio; a descrição é a explicação dele.</summary>
		public static Error VotacaoInvalida(string mensagem) =>
			Error.Validation("Intranet.Publicacao.VotacaoInvalida", mensagem);
	}

	/// <summary>Erros do recurso Votação.</summary>
	public static class Votacoes
	{
		/// <summary>Edição de opções, escolha múltipla ou tipo de uma votação que já recebeu votos.</summary>
		public static readonly Error JaTemVotos =
			Error.Validation("Intranet.Votacao.JaTemVotos", "Esta votação já tem votos: só o prazo pode mudar.");

		/// <summary>Tentativa de trocar entre votação aberta e secreta depois de criada.</summary>
		public static readonly Error TipoNaoMuda =
			Error.Validation(
				"Intranet.Votacao.TipoNaoMuda",
				"O tipo da votação (aberta ou secreta) não muda depois de criada.");

		/// <summary>Votação inexistente, arquivada, fora do ar ou fora do público de quem pede; é o mesmo erro para todos os casos.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Votacao.NotFound", "Votação não encontrada.");

		/// <summary>Regra do domínio recusou a ação; a descrição é a explicação dele.</summary>
		public static Error VotoRecusado(string mensagem) =>
			Error.Validation("Intranet.Votacao.VotoRecusado", mensagem);

		/// <summary>Um voto chegou entre a leitura e a gravação da edição da publicação.</summary>
		public static readonly Error MudouDuranteAEdicao =
			Error.Conflict(
				"Intranet.Votacao.MudouDuranteAEdicao",
				"A votação mudou enquanto você editava. Abra de novo e tente outra vez.");
	}

	/// <summary>Erros do recurso Inventário.</summary>
	public static class Inventario
	{
		/// <summary>Nome ausente ou vazio.</summary>
		public static readonly Error NomeRequired =
			Error.Validation("Intranet.Inventario.NomeRequired", "O nome é obrigatório.");

		/// <summary>Nome acima do limite configurado.</summary>
		public static Error NomeTooLong(int limit) =>
			Error.Validation("Intranet.Inventario.NomeTooLong", $"O nome excede o limite de {limit} caracteres.");

		/// <summary>Registro não encontrado no banco do tenant atual.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Inventario.NotFound", "Item de inventário não encontrado.");

		/// <summary>Tentativa de alterar um item já baixado — baixa é terminal.</summary>
		public static readonly Error ItemBaixado =
			Error.Validation(
				"Intranet.Inventario.ItemBaixado", "Um item baixado não aceita mais alterações.");

		/// <summary>Transição de status pedida não é válida a partir do status atual do item.</summary>
		public static readonly Error TransicaoInvalida =
			Error.Validation(
				"Intranet.Inventario.TransicaoInvalida",
				"Essa ação não é válida para o status atual do item.");

		/// <summary>Ação de atribuir sem um usuário informado.</summary>
		public static readonly Error UsuarioRequired =
			Error.Validation("Intranet.Inventario.UsuarioRequired", "Escolha um usuário para atribuir o item.");
	}

	/// <summary>Erros da gestão de acesso (perfis e usuários).</summary>
	public static class Acesso
	{
		/// <summary>SecureGate não configurado neste ambiente.</summary>
		public static readonly Error NaoConfigurado =
			Error.Unavailable(
				"Intranet.Acesso.NaoConfigurado",
				"O SecureGate não está configurado neste ambiente, então a gestão de acesso não está disponível.");

		/// <summary>SecureGate fora do ar, lento ou recusando — sem detalhe interno (ADR-0020).</summary>
		public static readonly Error Indisponivel =
			Error.Unavailable(
				"Intranet.Acesso.Indisponivel",
				"Não foi possível falar com o SecureGate agora. Tente novamente em instantes.");

		/// <summary>Perfil não informado.</summary>
		public static readonly Error PerfilRequired =
			Error.Validation("Intranet.Acesso.PerfilRequired", "Informe o perfil.");

		/// <summary>Nome fora da regra da plataforma.</summary>
		public static readonly Error PerfilNomeInvalido =
			Error.Validation(
				"Intranet.Acesso.PerfilNomeInvalido",
				"O nome do perfil aceita letras, dígitos, ponto, sublinhado e hífen, sem espaços, com até 100 caracteres.");

		/// <summary>Perfil inexistente no tenant.</summary>
		public static readonly Error PerfilNaoEncontrado =
			Error.NotFound("Intranet.Acesso.PerfilNaoEncontrado", "Perfil não encontrado.");

		/// <summary>Usuário inexistente no tenant.</summary>
		public static readonly Error UsuarioNaoEncontrado =
			Error.NotFound("Intranet.Acesso.UsuarioNaoEncontrado", "Usuário não encontrado.");

		/// <summary>Já existe um perfil com esse nome.</summary>
		public static readonly Error PerfilJaExiste =
			Error.Conflict("Intranet.Acesso.PerfilJaExiste", "Já existe um perfil com esse nome.");

		/// <summary>Perfil reservado da plataforma.</summary>
		public static readonly Error PerfilReservado =
			Error.Validation(
				"Intranet.Acesso.PerfilReservado",
				"Perfis reservados da plataforma não podem ser criados nem atribuídos por aqui.");

		/// <summary>Perfil do produto ou de setor não se exclui.</summary>
		public static readonly Error PerfilProtegido =
			Error.Validation(
				"Intranet.Acesso.PerfilProtegido",
				"Este perfil é do produto ou de um setor e não pode ser excluído. Para tirar um setor de uso, desative o setor.");

		/// <summary>Perfil com membros não se exclui.</summary>
		public static readonly Error PerfilComMembros =
			Error.Conflict("Intranet.Acesso.PerfilComMembros", "O perfil ainda tem membros. Retire todos antes de excluir.");

		/// <summary>Perfil usado por client de máquina do tenant (ADR-0037 da plataforma).</summary>
		public static readonly Error PerfilUsadoPorClient =
			Error.Conflict(
				"Intranet.Acesso.PerfilUsadoPorClient",
				"O perfil está em uso por uma credencial de sistema deste tenant. Retire-o da credencial antes de excluir.");

		/// <summary>E-mail ausente ou malformado no cadastro.</summary>
		public static readonly Error EmailInvalido =
			Error.Validation("Intranet.Acesso.EmailInvalido", "Informe um e-mail válido.");

		/// <summary>Já existe conta com o e-mail neste tenant.</summary>
		public static readonly Error EmailJaCadastrado =
			Error.Conflict("Intranet.Acesso.EmailJaCadastrado", "Já existe uma pessoa com este e-mail neste sistema.");

		/// <summary>A plataforma recusou o cadastro (dado inválido para ela).</summary>
		public static readonly Error CadastroRecusado =
			Error.Validation("Intranet.Acesso.CadastroRecusado", "O SecureGate recusou o cadastro. Confira o e-mail, o nome e os perfis.");

		/// <summary>Reenvio de convite para quem já tem senha ou não entra por senha.</summary>
		public static readonly Error ConviteNaoCabe =
			Error.Conflict("Intranet.Acesso.ConviteNaoCabe", "Esta pessoa já definiu a senha ou não entra por senha; não há convite a reenviar.");

		/// <summary>A plataforma recusou retirar o perfil (ex.: atribuição vinda de grupo do diretório).</summary>
		public static readonly Error RetiradaRecusada =
			Error.Conflict("Intranet.Acesso.RetiradaRecusada", "O SecureGate recusou retirar este perfil; ele pode ter vindo de um grupo do diretório.");

		/// <summary>
		/// A plataforma recusou permissão que nenhum produto declarou no catálogo (ADR-0039 da
		/// plataforma) — quase sempre erro de digitação, ou o sistema ainda não publicou o catálogo.
		/// </summary>
		public static readonly Error PermissoesForaDoCatalogo =
			Error.Validation(
				"Intranet.Acesso.PermissoesForaDoCatalogo",
				"O SecureGate recusou permissões que nenhum sistema declarou no catálogo. Confira a grafia, ou se o sistema já publicou o catálogo dele.");

		/// <summary>
		/// A pessoa não é membro do tenant em que se tentou atribuir ou retirar perfil (ADR-0040 da
		/// plataforma): perfis são por vínculo, e o vínculo vem antes.
		/// </summary>
		public static readonly Error PessoaNaoEMembro =
			Error.Conflict(
				"Intranet.Acesso.PessoaNaoEMembro",
				"Esta pessoa não é membro deste sistema. Inclua-a como membro antes de dar ou tirar perfis.");

		/// <summary>A pessoa já é membro do tenant (ADR-0040 da plataforma).</summary>
		public static readonly Error JaEMembro =
			Error.Conflict("Intranet.Acesso.JaEMembro", "Esta pessoa já faz parte deste sistema.");

		/// <summary>O vínculo com o tenant dono da conta não se suspende nem se remove.</summary>
		public static readonly Error VinculoDoDono =
			Error.Conflict(
				"Intranet.Acesso.VinculoDoDono",
				"A conta desta pessoa pertence a este sistema: o vínculo não se suspende nem se remove. Para tirar o acesso, desative a conta.");

		/// <summary>Operação sobre a conta pedida por um tenant que não é o dono dela.</summary>
		public static readonly Error ContaDeOutroSistema =
			Error.Conflict(
				"Intranet.Acesso.ContaDeOutroSistema",
				"A conta desta pessoa pertence a outro sistema. Aqui só dá para suspender, reativar ou remover o vínculo dela.");

		/// <summary>Mais permissões do que o limite por perfil.</summary>
		public static readonly Error PermissoesDemais =
			Error.Validation("Intranet.Acesso.PermissoesDemais", "Um perfil aceita no máximo 200 permissões.");

		/// <summary>Troca de directory id já configurado sem a confirmação explícita.</summary>
		public static readonly Error TrocaDeDiretorioNaoConfirmada =
			Error.Validation(
				"Intranet.Acesso.TrocaDeDiretorioNaoConfirmada",
				"Trocar o diretório muda de qual Entra ID as pessoas entram. Marque a confirmação para continuar.");

		/// <summary>Linhas de permissão fora do formato <c>recurso:acao</c>; cita até cinco.</summary>
		/// <param name="linhas">Linhas inválidas.</param>
		public static Error PermissoesInvalidas(IEnumerable<string> linhas)
		{
			ArgumentNullException.ThrowIfNull(linhas);

			var lista = linhas.ToList();
			var citadas = string.Join(", ", lista.Take(5));
			var resto = lista.Count > 5 ? $" e mais {lista.Count - 5}" : string.Empty;

			return Error.Validation(
				"Intranet.Acesso.PermissoesInvalidas",
				$"Fora do formato recurso:acao (minúsculas, dígitos e hífen): {citadas}{resto}. Nada foi gravado.");
		}

		/// <summary>Uma das permissões enviadas não está no formato canônico da plataforma.</summary>
		public static readonly Error PermissaoInvalida =
			Error.Validation("Intranet.Acesso.PermissaoInvalida", "Uma das permissões enviadas não é válida.");

		/// <summary>Deixaria a instalação sem <c>intranet-admin</c> ativo.</summary>
		public static readonly Error UltimoIntranetAdmin =
			Error.Validation(
				"Intranet.Acesso.UltimoIntranetAdmin",
				"Este é o último intranet-admin ativo. Atribua o perfil a outra pessoa antes.");

		/// <summary>O admin tentou retirar o próprio <c>intranet-admin</c>.</summary>
		public static readonly Error AutoRemocaoDeIntranetAdmin =
			Error.Validation(
				"Intranet.Acesso.AutoRemocaoDeIntranetAdmin",
				"Você não pode retirar o seu próprio perfil intranet-admin. Peça a outro intranet-admin.");

		/// <summary>O admin tentou desativar a própria conta.</summary>
		public static readonly Error AutoDesativacao =
			Error.Validation(
				"Intranet.Acesso.AutoDesativacao",
				"Você não pode desativar a sua própria conta.");

		/// <summary>A plataforma recusou a desativação (ex.: último operador da instalação).</summary>
		public static readonly Error DesativacaoRecusada =
			Error.Conflict(
				"Intranet.Acesso.DesativacaoRecusada",
				"A plataforma recusou a desativação (por exemplo, o último operador da instalação).");

		/// <summary>O admin tentou pré-visualizar a própria conta.</summary>
		public static readonly Error PreVisualizarASiMesmo =
			Error.Validation(
				"Intranet.Acesso.PreVisualizarASiMesmo",
				"Para ver a intranet como você mesmo, basta sair da pré-visualização.");

		/// <summary>Não há usuário identificado para quem pediu a pré-visualização.</summary>
		public static readonly Error PreVisualizacaoSemIdentidade =
			Error.Validation(
				"Intranet.Acesso.PreVisualizacaoSemIdentidade",
				"Não foi possível identificar quem está pedindo a pré-visualização.");
	}

	/// <summary>Erros do Diretório organizacional.</summary>
	public static class Diretorio
	{
		/// <summary>Usuário inexistente ou desativado — não aparece no diretório.</summary>
		public static readonly Error PessoaNaoEncontrada =
			Error.NotFound("Intranet.Diretorio.PessoaNaoEncontrada", "Pessoa não encontrada.");

		/// <summary>Foto acima do limite de tamanho.</summary>
		public static readonly Error FotoGrandeDemais =
			Error.Validation("Intranet.Diretorio.FotoGrandeDemais", "A foto passa de 10 MB.");

		/// <summary>Foto em formato que o processamento não aceita.</summary>
		public static readonly Error FotoFormatoNaoSuportado =
			Error.Validation("Intranet.Diretorio.FotoFormatoNaoSuportado", "Envie a foto em JPEG, PNG ou WebP.");

		/// <summary>Arquivo que não é uma imagem legível.</summary>
		public static readonly Error FotoInvalida =
			Error.Validation("Intranet.Diretorio.FotoInvalida", "Não foi possível ler esta imagem.");

		/// <summary>Recorte fora dos limites da foto.</summary>
		public static readonly Error FotoRecorteInvalido =
			Error.Validation("Intranet.Diretorio.FotoRecorteInvalido", "O recorte saiu dos limites da foto. Escolha de novo.");

		/// <summary>Pessoa sem foto cadastrada.</summary>
		public static readonly Error FotoNaoEncontrada =
			Error.NotFound("Intranet.Diretorio.FotoNaoEncontrada", "Esta pessoa não tem foto.");

		/// <summary>Nome acima do limite.</summary>
		public static Error NomeTooLong(int limite) =>
			Error.Validation("Intranet.Diretorio.NomeTooLong", $"O nome excede o limite de {limite} caracteres.");

		/// <summary>Cargo acima do limite.</summary>
		public static Error CargoTooLong(int limite) =>
			Error.Validation("Intranet.Diretorio.CargoTooLong", $"O cargo excede o limite de {limite} caracteres.");

		/// <summary>Ramal acima do limite.</summary>
		public static Error RamalTooLong(int limite) =>
			Error.Validation("Intranet.Diretorio.RamalTooLong", $"O ramal excede o limite de {limite} caracteres.");

		/// <summary>Texto "sobre" acima do limite.</summary>
		public static Error SobreTooLong(int limite) =>
			Error.Validation("Intranet.Diretorio.SobreTooLong", $"O texto \"sobre\" excede o limite de {limite} caracteres.");

		/// <summary>Setor inexistente, ou inativo para uma lotação nova.</summary>
		public static readonly Error SetorInvalido =
			Error.Validation("Intranet.Diretorio.SetorInvalido", "Escolha um setor existente e ativo.");

		/// <summary>Gestor que não é um usuário ativo do tenant.</summary>
		public static readonly Error GestorInvalido =
			Error.Validation("Intranet.Diretorio.GestorInvalido", "O gestor precisa ser um usuário ativo.");

		/// <summary>Autogestor.</summary>
		public static readonly Error GestorEhOProprio =
			Error.Validation("Intranet.Diretorio.GestorEhOProprio", "Ninguém pode ser gestor de si mesmo.");

		/// <summary>A escolha fecharia um ciclo de gestão.</summary>
		public static readonly Error GestorCriariaCiclo =
			Error.Validation(
				"Intranet.Diretorio.GestorCriariaCiclo",
				"Essa escolha faria a pessoa reportar, direta ou indiretamente, a si mesma.");

		/// <summary>Arquivo CSV que não dá para ler (vazio, grande demais, cabeçalho inválido...).</summary>
		public static Error CsvInvalido(string motivo) =>
			Error.Validation("Intranet.Diretorio.CsvInvalido", $"Não foi possível ler o arquivo: {motivo}");
	}

	/// <summary>Erros da árvore de itens de menu.</summary>
	public static class Menu
	{
		/// <summary>Nome ausente ou vazio.</summary>
		public static readonly Error NomeRequired =
			Error.Validation("Intranet.Menu.NomeRequired", "O nome é obrigatório.");

		/// <summary>Slug ausente ou vazio.</summary>
		public static readonly Error SlugRequired =
			Error.Validation("Intranet.Menu.SlugRequired", "O slug é obrigatório.");

		/// <summary>Já existe um item com esse slug entre os irmãos do mesmo pai.</summary>
		public static readonly Error SlugJaExisteEntreIrmaos =
			Error.Conflict("Intranet.Menu.SlugJaExisteEntreIrmaos", "Já existe um item com esse identificador neste nível.");

		/// <summary>O setor já tem um item do tipo pedido (Documentos ou Avisos, limitados a um por setor).</summary>
		public static readonly Error TipoJaExiste =
			Error.Conflict("Intranet.Menu.TipoJaExiste", "Este setor já tem um item desse tipo.");

		/// <summary>
		/// O pai informado não existe, é de outro setor, ou é Documentos/Avisos — que são folhas: com
		/// um filho, a página do recurso redirecionaria para ele e ficaria inalcançável.
		/// </summary>
		public static readonly Error PaiInvalido =
			Error.Validation(
				"Intranet.Menu.PaiInvalido",
				"Pai inválido para este item. Itens só ficam debaixo do setor ou de um item personalizado.");

		/// <summary>Item com filhos não se exclui — a relação com o pai seria perdida.</summary>
		public static readonly Error ItemComFilhos =
			Error.Conflict("Intranet.Menu.ItemComFilhos", "Este item tem itens debaixo dele. Exclua ou desative os filhos antes.");

		/// <summary>Ícone fora do formato do Bootstrap Icons.</summary>
		public static readonly Error IconeInvalido =
			Error.Validation("Intranet.Menu.IconeInvalido", "O ícone precisa ser uma classe do Bootstrap Icons, como 'bi-cash-coin'.");

		/// <summary>Nível de acesso fora dos valores conhecidos.</summary>
		public static readonly Error NivelDeAcessoInvalido =
			Error.Validation("Intranet.Menu.NivelDeAcessoInvalido", "Escolha quem vê o item no menu: quem lê ou quem escreve no setor.");

		/// <summary>Item não encontrado no banco do tenant atual.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Menu.NotFound", "Item de menu não encontrado.");

		/// <summary>A chave a mover não está mais na lista do menu.</summary>
		public static readonly Error PosicaoNotFound =
			Error.NotFound("Intranet.Menu.PosicaoNotFound", "O item não está mais no menu.");

		/// <summary>A linha raiz (Tipo = Setor) não é criável/editável/excluível pela tela.</summary>
		public static readonly Error RaizProtegida =
			Error.Validation("Intranet.Menu.RaizProtegida", "O item raiz do setor não pode ser alterado por aqui.");

		/// <summary>Só itens Personalizado se excluem — os embutidos só desativam.</summary>
		public static readonly Error TipoEmbutidoNaoExclui =
			Error.Validation("Intranet.Menu.TipoEmbutidoNaoExclui", "Este item é embutido no produto e só pode ser desativado, não excluído.");

		/// <summary>Tipo ausente do enum, ou <c>Setor</c> (a raiz não se cria pela tela).</summary>
		public static readonly Error TipoInvalido =
			Error.Validation("Intranet.Menu.TipoInvalido", "Tipo de item inválido.");

		/// <summary>Slug fora do formato de segmento de URL.</summary>
		public static readonly Error SlugInvalido =
			Error.Validation(
				"Intranet.Menu.SlugInvalido",
				"O identificador aceita só letras minúsculas sem acento, dígitos e hífen entre eles (ex.: relatorios-2026).");

		/// <summary>Nome, slug, rota ou ícone acima do tamanho da coluna.</summary>
		public static Error CampoMuitoLongo(string campo, int limite) =>
			Error.Validation("Intranet.Menu.CampoMuitoLongo", $"{campo} excede o limite de {limite} caracteres.");

		/// <summary>Rota que não é caminho local nem URL http(s) absoluta (ADR-0020: destino de redirect).</summary>
		public static readonly Error RotaInvalida =
			Error.Validation(
				"Intranet.Menu.RotaInvalida",
				"A rota precisa ser um caminho da própria intranet (começando com /) ou um endereço http/https completo.");
	}

	/// <summary>Erros dos links do menu principal.</summary>
	public static class LinksDoMenu
	{
		/// <summary>Link inexistente.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.LinksDoMenu.NotFound", "Link não encontrado.");

		/// <summary>Link sem rótulo.</summary>
		public static readonly Error RotuloRequired =
			Error.Validation("Intranet.LinksDoMenu.RotuloRequired", "Informe o rótulo do link.");

		/// <summary>Link sem URL.</summary>
		public static readonly Error UrlRequired =
			Error.Validation("Intranet.LinksDoMenu.UrlRequired", "Informe a URL do link.");

		/// <summary>Rótulo acima do limite de caracteres.</summary>
		public static readonly Error RotuloMuitoLongo =
			Error.Validation("Intranet.LinksDoMenu.RotuloMuitoLongo", "O rótulo excede o limite de 256 caracteres.");

		/// <summary>URL acima do limite de caracteres.</summary>
		public static readonly Error UrlMuitoLonga =
			Error.Validation("Intranet.LinksDoMenu.UrlMuitoLonga", "A URL excede o limite de 512 caracteres.");
	}

	/// <summary>Erros dos links do setor.</summary>
	public static class Links
	{
		/// <summary>Setor sem nó de links, ou item que não está debaixo dele (outro setor, outro tipo de item, o próprio nó).</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Links.NotFound", "Links não encontrado neste setor.");

		/// <summary>Grupo de destino que não é um grupo de links do setor.</summary>
		public static readonly Error GrupoInvalido =
			Error.Validation("Intranet.Links.GrupoInvalido", "Escolha um grupo deste setor.");

		/// <summary>Link sem endereço.</summary>
		public static readonly Error EnderecoRequired =
			Error.Validation("Intranet.Links.EnderecoRequired", "Informe o endereço do link.");
	}

	/// <summary>Erros do recurso Vencimentos.</summary>
	public static class Vencimentos
	{
		/// <summary>Item não encontrado no setor da rota.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Vencimentos.NotFound", "Vencimento não encontrado.");

		/// <summary>Título ausente ou vazio.</summary>
		public static readonly Error TituloRequired =
			Error.Validation("Intranet.Vencimentos.TituloRequired", "O título é obrigatório.");

		/// <summary>Título acima do limite configurado.</summary>
		public static Error TituloTooLong(int limit) =>
			Error.Validation("Intranet.Vencimentos.TituloTooLong", $"O título excede o limite de {limit} caracteres.");

		/// <summary>Descrição acima do limite configurado.</summary>
		public static Error DescricaoTooLong(int limit) =>
			Error.Validation("Intranet.Vencimentos.DescricaoTooLong", $"A descrição excede o limite de {limit} caracteres.");

		/// <summary>Observação da renovação acima do limite configurado.</summary>
		public static Error ObservacaoTooLong(int limit) =>
			Error.Validation("Intranet.Vencimentos.ObservacaoTooLong", $"A observação excede o limite de {limit} caracteres.");

		/// <summary>Antecedências fora de 1 a 6 valores distintos entre 1 e 365 dias.</summary>
		public static readonly Error AntecedenciasInvalidas =
			Error.Validation(
				"Intranet.Vencimentos.AntecedenciasInvalidas",
				"Informe de 1 a 6 antecedências distintas, cada uma entre 1 e 365 dias.");

		/// <summary>Nova data que não é posterior ao vencimento atual e a hoje.</summary>
		public static readonly Error DataDeRenovacaoInvalida =
			Error.Validation(
				"Intranet.Vencimentos.DataDeRenovacaoInvalida",
				"A nova data deve ser posterior ao vencimento atual e a hoje.");

		/// <summary>Tentativa de alterar um vencimento já encerrado.</summary>
		public static readonly Error Encerrado =
			Error.Validation("Intranet.Vencimentos.Encerrado", "Um vencimento encerrado não aceita alterações.");

		/// <summary>Tentativa de reativar um vencimento que não está encerrado.</summary>
		public static readonly Error NaoEncerrado =
			Error.Validation("Intranet.Vencimentos.NaoEncerrado", "Só um vencimento encerrado pode ser reativado.");

		/// <summary>Responsável sem Role no setor do vencimento.</summary>
		public static readonly Error ResponsavelSemAcesso =
			Error.Validation(
				"Intranet.Vencimentos.ResponsavelSemAcesso",
				"O responsável precisa ter acesso ao setor do vencimento.");
	}

	/// <summary>Erros do recurso Salas.</summary>
	public static class Salas
	{
		/// <summary>Sala inexistente.</summary>
		public static readonly Error NotFound =
			Error.NotFound("Intranet.Salas.NotFound", "Sala não encontrada.");

		/// <summary>Nome ausente ou vazio.</summary>
		public static readonly Error NomeRequired =
			Error.Validation("Intranet.Salas.NomeRequired", "O nome da sala é obrigatório.");

		/// <summary>Nome acima do limite.</summary>
		public static Error NomeTooLong(int limit) =>
			Error.Validation("Intranet.Salas.NomeTooLong", $"O nome da sala excede o limite de {limit} caracteres.");

		/// <summary>Outra sala já usa o nome, sem diferenciar maiúsculas.</summary>
		public static readonly Error NomeEmUso =
			Error.Validation("Intranet.Salas.NomeEmUso", "Já existe uma sala com esse nome.");

		/// <summary>Capacidade zero ou negativa.</summary>
		public static readonly Error CapacidadeInvalida =
			Error.Validation("Intranet.Salas.CapacidadeInvalida", "A capacidade deve ser maior que zero.");

		/// <summary>Localização acima do limite.</summary>
		public static Error LocalizacaoTooLong(int limit) =>
			Error.Validation("Intranet.Salas.LocalizacaoTooLong", $"A localização excede o limite de {limit} caracteres.");

		/// <summary>Recursos acima do limite.</summary>
		public static Error RecursosTooLong(int limit) =>
			Error.Validation("Intranet.Salas.RecursosTooLong", $"Os recursos excedem o limite de {limit} caracteres.");

		/// <summary>E-mail da agenda malformado ou acima do limite.</summary>
		public static readonly Error EmailInvalido =
			Error.Validation("Intranet.Salas.EmailInvalido", "O e-mail da sala na agenda é inválido.");

		/// <summary>Exclusão de sala com reserva que ainda não terminou.</summary>
		public static readonly Error TemReservaFutura =
			Error.Validation("Intranet.Salas.TemReservaFutura", "Esta sala tem reservas futuras. Desative-a em vez de excluir.");
		/// <summary>Título da reserva ausente ou vazio.</summary>
		public static readonly Error TituloRequired =
			Error.Validation("Intranet.Salas.TituloRequired", "O título da reserva é obrigatório.");

		/// <summary>Título da reserva acima do limite.</summary>
		public static Error TituloTooLong(int limit) =>
			Error.Validation("Intranet.Salas.TituloTooLong", $"O título da reserva excede o limite de {limit} caracteres.");

		/// <summary>Descrição da reserva acima do limite.</summary>
		public static Error DescricaoTooLong(int limit) =>
			Error.Validation("Intranet.Salas.DescricaoTooLong", $"A descrição da reserva excede o limite de {limit} caracteres.");

		/// <summary>Fim antes do início, minuto fora do passo ou hora local inexistente ou ambígua.</summary>
		public static readonly Error HorarioInvalido =
			Error.Validation("Intranet.Salas.HorarioInvalido", "Horário inválido. Use horas de 15 em 15 minutos, com o fim depois do início.");

		/// <summary>Início da reserva já passou.</summary>
		public static readonly Error NoPassado =
			Error.Validation("Intranet.Salas.NoPassado", "Não é possível reservar um horário que já começou.");

		/// <summary>Convidado que não é usuário ativo do Diretório.</summary>
		public static readonly Error ConvidadoInvalido =
			Error.Validation("Intranet.Salas.ConvidadoInvalido", "Há convidado que não é uma pessoa ativa do Diretório.");

		/// <summary>Convidados acima do limite.</summary>
		public static Error ConvidadosDemais(int limit) =>
			Error.Validation("Intranet.Salas.ConvidadosDemais", $"Uma reserva aceita até {limit} convidados.");

		/// <summary>Outra reserva ocupa o horário na mesma sala.</summary>
		public static Error Conflito(string quem, TimeOnly inicio, TimeOnly fim) =>
			Error.Conflict("Intranet.Salas.Conflito", $"Sala ocupada das {inicio:HH\\:mm} às {fim:HH\\:mm} por {quem}.");

		/// <summary>Reserva inexistente ou que a pessoa não pode mexer.</summary>
		public static readonly Error ReservaNotFound =
			Error.NotFound("Intranet.Salas.ReservaNotFound", "Reserva não encontrada.");

		/// <summary>Alteração ou cancelamento de reserva que já começou.</summary>
		public static readonly Error JaComecou =
			Error.Validation("Intranet.Salas.JaComecou", "Esta reserva já começou e não pode mais ser alterada.");

		/// <summary>Pedido para tentar de novo o espelhamento de uma reserva que não falhou.</summary>
		public static readonly Error EspelhamentoNaoFalhou =
			Error.Validation("Intranet.Salas.EspelhamentoNaoFalhou", "Só o espelhamento que falhou pode ser tentado de novo.");

		/// <summary>Falha ao consultar o Diretório.</summary>
		public static readonly Error DiretorioIndisponivel =
			Error.Failure("Intranet.Salas.DiretorioIndisponivel", "Não foi possível consultar o Diretório agora. Tente de novo.");
	}

	/// <summary>Erros do motor de processos.</summary>
	public static class Processos
	{
		/// <summary>Modelo inexistente, de outro setor ou que a pessoa não pode ver ou alterar.</summary>
		public static readonly Error ModeloNotFound =
			Error.NotFound("Intranet.Processos.ModeloNotFound", "Modelo de processo não encontrado.");

		/// <summary>Setor do modelo inexistente, inativo ou que a pessoa não pode alterar.</summary>
		public static readonly Error SetorNotFound =
			Error.NotFound("Intranet.Processos.SetorNotFound", "Setor não encontrado.");

		/// <summary>Etapa inexistente no modelo.</summary>
		public static readonly Error EtapaNotFound =
			Error.NotFound("Intranet.Processos.EtapaNotFound", "Etapa não encontrada neste modelo.");

		/// <summary>Nome do modelo ausente ou vazio.</summary>
		public static readonly Error NomeRequired =
			Error.Validation("Intranet.Processos.NomeRequired", "O nome do modelo é obrigatório.");

		/// <summary>Nome do modelo acima do limite.</summary>
		public static Error NomeTooLong(int limit) =>
			Error.Validation("Intranet.Processos.NomeTooLong", $"O nome do modelo excede o limite de {limit} caracteres.");

		/// <summary>Descrição do modelo acima do limite.</summary>
		public static Error DescricaoTooLong(int limit) =>
			Error.Validation("Intranet.Processos.DescricaoTooLong", $"A descrição do modelo excede o limite de {limit} caracteres.");

		/// <summary>Valor de "quem pode abrir" fora do conjunto conhecido.</summary>
		public static readonly Error QuemPodeAbrirInvalido =
			Error.Validation("Intranet.Processos.QuemPodeAbrirInvalido", "Escolha quem pode abrir o processo.");

		/// <summary>Outro modelo do mesmo setor usa o nome, sem diferenciar maiúsculas.</summary>
		public static readonly Error NomeEmUso =
			Error.Validation("Intranet.Processos.NomeEmUso", "Já existe um modelo com esse nome neste setor.");

		/// <summary>Setor responsável da etapa inexistente ou inativo.</summary>
		public static readonly Error SetorInvalido =
			Error.Validation("Intranet.Processos.SetorInvalido", "O setor responsável pela etapa não existe ou está inativo.");

		/// <summary>Exclusão de modelo que já originou casos.</summary>
		public static readonly Error ModeloTemCasos =
			Error.Validation("Intranet.Processos.ModeloTemCasos", "Este modelo já tem casos. Desative-o em vez de excluir.");

		/// <summary>Dados da etapa recusados pelo domínio; a descrição é a explicação dele.</summary>
		public static Error EtapaInvalida(string mensagem) =>
			Error.Validation("Intranet.Processos.EtapaInvalida", mensagem);

		/// <summary>Dados do modelo recusados pelo domínio; a descrição é a explicação dele.</summary>
		public static Error ModeloInvalido(string mensagem) =>
			Error.Validation("Intranet.Processos.ModeloInvalido", mensagem);

		/// <summary>Caso inexistente ou que a pessoa não pode ver.</summary>
		public static readonly Error CasoNotFound =
			Error.NotFound("Intranet.Processos.CasoNotFound", "Caso de processo não encontrado.");

		/// <summary>Anexo inexistente no caso.</summary>
		public static readonly Error AnexoNotFound =
			Error.NotFound("Intranet.Processos.AnexoNotFound", "Anexo não encontrado.");

		/// <summary>Etapa inexistente no caso.</summary>
		public static readonly Error EtapaDoCasoNotFound =
			Error.NotFound("Intranet.Processos.EtapaDoCasoNotFound", "Etapa não encontrada neste caso.");

		/// <summary>Modelo sem etapas não abre caso.</summary>
		public static readonly Error ModeloSemEtapas =
			Error.Validation("Intranet.Processos.ModeloSemEtapas", "Este modelo não tem etapas e não pode ser aberto.");

		/// <summary>Título do caso ausente ou vazio.</summary>
		public static readonly Error TituloRequired =
			Error.Validation("Intranet.Processos.TituloRequired", "O título do caso é obrigatório.");

		/// <summary>Motivo do cancelamento ausente ou vazio.</summary>
		public static readonly Error MotivoRequired =
			Error.Validation("Intranet.Processos.MotivoRequired", "Informe o motivo do cancelamento.");

		/// <summary>Comentário ausente ou vazio.</summary>
		public static readonly Error ComentarioRequired =
			Error.Validation("Intranet.Processos.ComentarioRequired", "O comentário não pode ser vazio.");

		/// <summary>A pessoa vê o caso, mas a etapa é de outro setor (ou de setor desativado, que só o administrador atende).</summary>
		public static readonly Error EtapaDeOutroSetor =
			Error.Validation("Intranet.Processos.EtapaDeOutroSetor", "Esta etapa pertence a outro setor.");

		/// <summary>A pessoa vê o caso, mas não pode cancelá-lo.</summary>
		public static readonly Error CancelamentoNaoPermitido =
			Error.Validation("Intranet.Processos.CancelamentoNaoPermitido", "Só quem abriu o caso ou o setor dono do processo pode cancelá-lo.");

		/// <summary>Itens do checklist ainda desmarcados.</summary>
		public static readonly Error ItensPendentes =
			Error.Validation("Intranet.Processos.ItensPendentes", "Marque todos os itens da etapa antes de concluí-la.");

		/// <summary>O caso já terminou (concluído ou cancelado).</summary>
		public static readonly Error CasoEncerrado =
			Error.Conflict("Intranet.Processos.CasoEncerrado", "O caso já foi encerrado.");

		/// <summary>A etapa não está aberta (aguarda dependências, já foi concluída ou foi cancelada).</summary>
		public static readonly Error EtapaNaoAberta =
			Error.Conflict("Intranet.Processos.EtapaNaoAberta", "A etapa não está aberta.");

		/// <summary>Anexo acima do limite de tamanho.</summary>
		public static Error AnexoGrandeDemais(long limiteEmBytes) =>
			Error.Validation(
				"Intranet.Processos.AnexoGrandeDemais",
				$"O anexo excede o limite de {limiteEmBytes / (1024 * 1024)} MB.");

		/// <summary>Anexo vazio, de extensão não aceita ou cujo conteúdo não corresponde à extensão.</summary>
		public static readonly Error AnexoNaoAceito =
			Error.Validation("Intranet.Processos.AnexoNaoAceito", "O arquivo anexado está vazio ou não é de um tipo aceito.");

		/// <summary>Dados do caso recusados pelo domínio; a descrição é a explicação dele.</summary>
		public static Error CasoInvalido(string mensagem) =>
			Error.Validation("Intranet.Processos.CasoInvalido", mensagem);
	}
}
