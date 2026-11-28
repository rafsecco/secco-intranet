# Motor de processos — plano de implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** cada setor escreve seus processos (etapas com setor responsável, prazo, instruções, itens e dependências); cada caso copia o modelo, abre as etapas conforme as dependências se cumprem, avisa os setores pelo sino e guarda o que foi feito.

**Architecture:** fatia nova `Processos` nas quatro camadas, no molde de Vencimentos e Salas. O modelo e o caso são agregados separados; ao abrir, o caso copia as etapas do modelo. A regra de abrir etapas vive no `CasoDeProcesso`. Gravações no caso travam a linha dele, pela mesma peça que hoje trava a sala (generalizada). Prazos vencidos são achados por um processo em segundo plano por tenant, como o de vencimentos.

**Tech Stack:** .NET 10, ASP.NET Core MVC, EF Core 10 (SQL Server e PostgreSQL), xUnit, AwesomeAssertions, Testcontainers, Playwright (opt-in com `SECCO_UI_TESTS=1`).

**Spec:** [docs/specs/2026-11-28-motor-de-processos-design.md](../specs/2026-11-28-motor-de-processos-design.md)

## Global Constraints

- Migration sempre em par, mesmo nome nos dois projetos de migrations, gerada com `dotnet ef` (`dotnet tool restore`). Nomes pela convenção da ADR-0017; sem `HasColumnName`.
- Todo POST com `[ValidateAntiForgeryToken]`. Sem `style=""`, `<script>` inline nem `onclick` (CSP em Enforce). Tudo funciona sem JavaScript.
- Sem permissão para ver ou agir: 404, nunca 403.
- Testes com AwesomeAssertions. Dados fictícios (`exemplo.test`).
- Views do core em `src/Secco.Intranet.Web/Views`; CSS do tema igual em `Themes.Vertical` e `Themes.Horizontal`, com `theme.css` reconstruído (`npm ci && npm run build`).
- Instante no banco em UTC (`DateTimeOffset`, offset zero — o Npgsql exige); o fuso da instalação entra só no cálculo de vencimento e na tela.
- Datas mostradas pelo `FormatoDeDatas` (`@Formato`), nunca formato fixo.
- Limites da spec: modelo nome 120 (único no setor), descrição 1000, 1 a 30 etapas; etapa nome 120, prazo 1 a 365 dias, instruções 4000, 0 a 20 itens de até 200; caso título 200, descrição 4000; comentário 4000; motivo de cancelamento 1000.
- Anexos pelo `IArquivoStore` (pasta lógica `processos/anexos`), com o limite `TamanhoMaximoBytes` das opções de documentos.
- Instruções em Markdown pelo `IRenderizadorMarkdown` do Mural.
- Commits direto na `main` (ou worktree com avanço rápido); `git branch --show-current` antes de cada commit.
- Texto de tela em português.

## Review Focus

1. **Etapa que depende de duas que terminam quase juntas** (a 5 depende da 2 e da 4, concluídas por pessoas diferentes ao mesmo tempo): a 5 abre uma vez só e recebe um aviso só. Teste na Tarefa 3.
2. **Excluir ou reordenar uma etapa do modelo da qual outras dependem**: a dependência que deixaria de apontar para trás some, e a tela diz quais etapas perderam dependência. Teste na Tarefa 1.
3. **Setor responsável desativado ou excluído com o caso aberto**: a etapa continua visível com o nome do setor guardado na cópia, e só o `intranet-admin` a conclui. Testes nas Tarefas 2 e 5.
4. **Desmarcar item de etapa já concluída, ou marcar em caso cancelado**: recusado, nada muda. Teste na Tarefa 5.
5. **Pessoa sem nenhum setor com escrita abre "Processos"**: vê só "Que eu abri" e "Abrir um caso", sem erro e sem contagem no menu. Teste na Tarefa 8.

---

### Task 1: domínio do modelo

**Files:**
- Create: `src/Secco.Intranet.Domain/Processos/ModeloDeProcesso.cs`, `EtapaDoModelo.cs`, `QuemPodeAbrir.cs`
- Test: `tests/Secco.Intranet.Tests/Unit/ModeloDeProcessoTests.cs`

**Interfaces (Produces):**

```csharp
public enum QuemPodeAbrir { SetorDono = 0, QualquerPessoa = 1 }

public sealed class ModeloDeProcesso : BaseEntity
{
    public const int NomeMaximo = 120, DescricaoMaxima = 1000, MaximoDeEtapas = 30;
    public ModeloDeProcesso(Guid setorId, string nome, string? descricao, QuemPodeAbrir quemPodeAbrir);
    public Guid SetorId; public string Nome; public string? Descricao; public QuemPodeAbrir QuemPodeAbrir; public bool Ativo;
    public IReadOnlyList<EtapaDoModelo> Etapas;                       // na ordem (Ordem 0..n-1)
    public void Editar(string nome, string? descricao, QuemPodeAbrir quemPodeAbrir);
    public void Ativar(); public void Desativar();
    public EtapaDoModelo AdicionarEtapa(DadosDaEtapa dados);          // dependências padrão: a anterior
    public void EditarEtapa(Guid etapaId, DadosDaEtapa dados);
    public IReadOnlyList<string> MoverEtapa(Guid etapaId, int novaOrdem);   // nomes das etapas que perderam dependência
    public IReadOnlyList<string> ExcluirEtapa(Guid etapaId);                // idem
}

public sealed record DadosDaEtapa(string Nome, Guid SetorResponsavelId, int PrazoEmDias, string? Instrucoes,
    IReadOnlyList<string> Itens, IReadOnlyList<Guid>? Dependencias);      // null = padrão (a anterior)

public sealed class EtapaDoModelo : BaseEntity
{
    public const int NomeMaximo = 120, InstrucoesMaxima = 4000, MaximoDeItens = 20, ItemMaximo = 200, PrazoMinimo = 1, PrazoMaximo = 365;
    public Guid ModeloId; public int Ordem; public string Nome; public Guid SetorResponsavelId; public int PrazoEmDias;
    public string? Instrucoes; public IReadOnlyList<string> Itens; public IReadOnlyList<Guid> Dependencias;   // ids de etapas do mesmo modelo
}
```

Regras (`DomainInvariantException`): limites da Global Constraints; dependência só de etapa com `Ordem` menor no mesmo modelo, sem repetir; itens sem texto vazio (cortados nas pontas). `AdicionarEtapa` além de 30 lança. Itens e dependências são guardados como listas no próprio registro da etapa (conversão para texto, como `Antecedencias` em `ItemVencimentoConfiguration`). `MoverEtapa` e `ExcluirEtapa` renumeram as ordens e retiram de cada etapa as dependências que deixaram de apontar para trás (ou que apontavam para a excluída), devolvendo os nomes das afetadas.

- [ ] **Step 1: Testes que falham** em `ModeloDeProcessoTests`: `Construtor_NomeVazio_Lanca`, `AdicionarEtapa_PrimeiraSemDependencia_SeguintesDependemDaAnterior`, `AdicionarEtapa_DependenciaExplicitaDeDuasAnteriores_Grava` (a 5 depende da 2 e da 4), `AdicionarEtapa_DependenciaParaFrente_Lanca`, `AdicionarEtapa_TrigesimaPrimeira_Lanca`, `Etapa_PrazoZeroOu366_Lanca`, `Etapa_21Itens_Lanca`, `Etapa_ItensComEspaco_SaoCortadosEVaziosLancam`, `MoverEtapa_ParaAntesDaDependencia_RetiraEDevolveONome`, `ExcluirEtapa_DeQueOutraDepende_RetiraEDevolveONome`, `MoverEtapa_RenumeraAsOrdens`.
- [ ] **Step 2:** `dotnet test tests/Secco.Intranet.Tests --filter "FullyQualifiedName~ModeloDeProcessoTests"` → não compila.
- [ ] **Step 3: Implementar** as três classes no molde de `ItemVencimento` e `Reserva` (construtor privado de rehidratação, `CreatedAt`, coleção com campo privado).
- [ ] **Step 4:** rodar → passam.
- [ ] **Step 5: Commit** `feat(processos): dominio do modelo de processo`.

### Task 2: domínio do caso

**Files:**
- Create: `src/Secco.Intranet.Domain/Processos/CasoDeProcesso.cs`, `EtapaDoCaso.cs`, `ItemDaEtapa.cs`, `ComentarioDoCaso.cs`, `AnexoDoCaso.cs`, `EstadoDoCaso.cs`, `EstadoDaEtapa.cs`
- Test: `tests/Secco.Intranet.Tests/Unit/CasoDeProcessoTests.cs`

**Interfaces:**
- Consumes: Tarefa 1.
- Produces:

```csharp
public enum EstadoDoCaso { EmAndamento = 0, Concluido = 1, Cancelado = 2 }
public enum EstadoDaEtapa { Aguardando = 0, Aberta = 1, Concluida = 2, Cancelada = 3 }

public sealed record Autor(Guid UsuarioId, string Nome);

public sealed class CasoDeProcesso : BaseEntity
{
    public const int TituloMaximo = 200, DescricaoMaxima = 4000, ComentarioMaximo = 4000, MotivoMaximo = 1000;
    // Copia as etapas (nome, setor id e nome, prazo, instruções, itens, dependências remapeadas para os ids das cópias)
    // e abre as que não têm dependência.
    public static CasoDeProcesso Abrir(ModeloDeProcesso modelo, IReadOnlyDictionary<Guid, string> nomesDosSetores,
        string titulo, string? descricao, Autor quemAbriu, DateTimeOffset agora, Func<DateTimeOffset, int, DateOnly> calcularVencimento);
    public Guid ModeloId; public Guid SetorDonoId; public string NomeDoModelo; public string Titulo; public string? Descricao;
    public Autor AbertoPor; public DateTimeOffset AbertoEm; public EstadoDoCaso Estado; public DateTimeOffset? TerminadoEm;
    public string? MotivoDoCancelamento; public int Versao;            // +1 a cada mudança (token de concorrência)
    public IReadOnlyList<EtapaDoCaso> Etapas; public IReadOnlyList<ComentarioDoCaso> Comentarios; public IReadOnlyList<AnexoDoCaso> Anexos;
    public void MarcarItem(Guid etapaId, int indiceDoItem, bool marcado, Autor quem, DateTimeOffset agora);
    public IReadOnlyList<EtapaDoCaso> ConcluirEtapa(Guid etapaId, string? comentario, Autor quem, DateTimeOffset agora,
        Func<DateTimeOffset, int, DateOnly> calcularVencimento);      // devolve as que abriram
    public void Cancelar(string motivo, Autor quem, DateTimeOffset agora);
    public void Comentar(string texto, Autor quem, DateTimeOffset agora);
    public void Anexar(AnexoDoCaso anexo);                             // anexo pode ter EtapaId (da conclusão) ou não
    public IEnumerable<Guid> SetoresEnvolvidos();                      // dono + responsáveis das etapas
}

public sealed class EtapaDoCaso : BaseEntity
{
    public Guid CasoId; public int Ordem; public string Nome; public Guid SetorResponsavelId; public string NomeDoSetor;
    public int PrazoEmDias; public string? Instrucoes; public IReadOnlyList<Guid> Dependencias; public EstadoDaEtapa Estado;
    public DateTimeOffset? AbertaEm; public DateOnly? VenceEm;          // calculado na abertura pelo chamador (ver abaixo)
    public Autor? ConcluidaPor; public DateTimeOffset? ConcluidaEm; public string? ComentarioDaConclusao;
    public bool AvisoDeAtrasoEnviado; public IReadOnlyList<ItemDaEtapa> Itens;
    public bool Atrasada(DateOnly hoje);                               // Aberta && hoje > VenceEm
}

public sealed class ItemDaEtapa : BaseEntity { public int Indice; public string Texto; public bool Marcado; public Autor? MarcadoPor; public DateTimeOffset? MarcadoEm; }
public sealed class ComentarioDoCaso : BaseEntity { public Autor Autor; public string Texto; public DateTimeOffset Em; }
public sealed class AnexoDoCaso : BaseEntity { public Guid? EtapaId; public string NomeDoArquivo; public string TipoDeConteudo; public long Tamanho;
    public string CaminhoRelativo; public string ChaveEmbrulhada; public Autor EnviadoPor; public DateTimeOffset EnviadoEm; }
```

**Vencimento:** o domínio não conhece fuso. `Abrir` e `ConcluirEtapa` recebem `calcularVencimento(abertaEm, prazoEmDias)`, que a aplicação monta com o fuso da instalação (`RelogioDeProcessos`, Tarefa 5): `VenceEm = dia local da abertura + PrazoEmDias` (aberta em 28/11 com 3 dias vence no fim de 01/12).

Regras (`DomainInvariantException`): marcar, concluir, comentar e cancelar só com o caso `EmAndamento`; marcar e concluir só em etapa `Aberta`; concluir exige todos os itens marcados; ao concluir, abre cada etapa `Aguardando` cujas dependências estão todas `Concluida`; se todas as etapas estão concluídas, o caso vira `Concluido` com `TerminadoEm`; cancelar põe `Cancelada` nas etapas não concluídas e grava o motivo. Toda mudança soma `Versao`. `Autor.Nome` e `NomeDoSetor` são cópias (a pessoa ou o setor podem mudar de nome depois).

- [ ] **Step 1: Testes que falham** em `CasoDeProcessoTests`:

```csharp
[Fact] public void Abrir_Fila_SoAPrimeiraAbre_ComVencimentoCalculado()
[Fact] public void Abrir_TresSemDependencia_TodasAbrem()
[Fact] public void Abrir_AlterarOModeloDepois_NaoMudaOCaso()
[Fact] public void Concluir_ADaQualAQuintaDepende_SoAbreQuandoASegundaEAQuartaTerminam()   // 1→{2,3,4}, 5←{2,4}
[Fact] public void Concluir_TerceiraNaoSeguraAQuinta()
[Fact] public void Concluir_ComItemDesmarcado_Lanca()
[Fact] public void Concluir_EtapaAguardando_Lanca()
[Fact] public void Concluir_Ultima_TerminaOCaso()
[Fact] public void Cancelar_EtapasNaoConcluidasViramCanceladas_EMarcarDepoisLanca()
[Fact] public void MarcarItem_EtapaConcluida_Lanca()
[Fact] public void Atrasada_SoDepoisDoDiaDoVencimento()
[Fact] public void SetorDaEtapa_GuardaONomeCopiado()
[Fact] public void TodaMudanca_SomaVersao()
```

- [ ] **Step 2:** rodar → não compila. **Step 3: Implementar.** **Step 4:** rodar → passam.
- [ ] **Step 5: Commit** `feat(processos): dominio do caso de processo`.

### Task 3: persistência, migration e trava do caso

**Files:**
- Create: `src/Secco.Intranet.Application/Processos/IModeloDeProcessoRepository.cs`, `ICasoDeProcessoRepository.cs`
- Create: `src/Secco.Intranet.Infrastructure/Mappings/ModeloDeProcessoConfiguration.cs`, `CasoDeProcessoConfiguration.cs`; `Repositories/ModeloDeProcessoRepository.cs`, `CasoDeProcessoRepository.cs`
- Rename and generalize: `src/Secco.Intranet.Infrastructure/Salas/TravaDeSala.cs` → `src/Secco.Intranet.Infrastructure/Persistencia/TravaDeLinha.cs`, usado pelo `ReservaRepository` e pelo `CasoDeProcessoRepository`
- Modify: `IntranetDbContext.cs`, `IntranetInfrastructureExtensions.cs`
- Create: migration `MotorDeProcessos` nos dois projetos
- Test: `tests/Secco.Intranet.Tests/Integration/ProcessoPersistenciaTests.cs`, `ProcessoConcorrenciaTests.cs`

**Interfaces (Produces):**

```csharp
public interface IModeloDeProcessoRepository
{
    Task AddAsync(ModeloDeProcesso modelo, CancellationToken ct = default);
    Task<ModeloDeProcesso?> GetAsync(Guid id, CancellationToken ct = default);                     // rastreado, com etapas
    Task<IReadOnlyList<ModeloDeProcesso>> ListarDoSetorAsync(Guid setorId, CancellationToken ct = default);
    Task<IReadOnlyList<ModeloDeProcesso>> ListarAtivosAsync(CancellationToken ct = default);       // para "Abrir um caso"
    Task<bool> NomeEmUsoAsync(Guid setorId, string nome, Guid? ignorarId, CancellationToken ct = default); // sem diferenciar maiúsculas
    Task<bool> TemCasoAsync(Guid modeloId, CancellationToken ct = default);
    void Remover(ModeloDeProcesso modelo);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface ICasoDeProcessoRepository
{
    Task<T> ComCasoTravadoAsync<T>(Guid casoId, Func<CancellationToken, Task<T>> acao, CancellationToken ct = default);
    Task AddAsync(CasoDeProcesso caso, CancellationToken ct = default);
    Task<CasoDeProcesso?> GetAsync(Guid id, CancellationToken ct = default);                       // rastreado, completo
    Task<IReadOnlyList<EtapaPendente>> ListarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default);
    Task<int> ContarEtapasAbertasDosSetoresAsync(IReadOnlySet<Guid> setores, CancellationToken ct = default);
    Task<IReadOnlyList<CasoDeProcesso>> ListarAbertosPorAsync(Guid usuarioId, CancellationToken ct = default); // sem os terminados há mais de 30 dias
    Task<IReadOnlyList<CasoDeProcesso>> ListarComEtapaVencidaSemAvisoAsync(DateOnly hoje, int limite, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public sealed record EtapaPendente(Guid CasoId, string TituloDoCaso, Guid EtapaId, string NomeDaEtapa, Guid SetorId, string NomeDoSetor, DateOnly VenceEm);
```

`TravaDeLinha.AdquirirAsync<TEntidade>(DbContext contexto, Guid id, CancellationToken ct)`: o mesmo SQL e as mesmas salvaguardas da trava da sala de hoje (nome de tabela e coluna do modelo do EF, id como parâmetro, uma variante por banco), agora para qualquer entidade com chave `Guid`. O `ReservaRepository` passa a chamar `TravaDeLinha.AdquirirAsync<Sala>`; os testes de concorrência das salas continuam passando. `Versao` do caso é token de concorrência (`IsConcurrencyToken`), como na reserva. Etapas, itens, comentários e anexos com `ValueGeneratedNever` no Id (nascem com Id no construtor; lição da reserva). `Autor` mapeado como tipo complexo (duas colunas). Índices: etapas por `(SetorResponsavelId, Estado)`; casos por `AbertoPor.UsuarioId`; modelo único por `(SetorId, Nome)`.

- [ ] **Step 1: Mapeamentos, DbSets e migration em par** (`dotnet ef migrations add MotorDeProcessos ...` nos dois projetos). Conferir que só entram tabelas novas, com nomes da convenção.
- [ ] **Step 2: Testes que falham.** `ProcessoPersistenciaTests`: `Modelo_ComEtapasItensEDependencias_LeDeVolta`, `Caso_AbertoConcluidoComComentarioEAnexo_LeDeVolta`, `ListarEtapasAbertasDosSetores_SoAbertasDosSetoresPedidos`, `ListarComEtapaVencidaSemAviso_IgnoraAvisadasENaoVencidas`, `NomeEmUso_IgnoraMaiusculas_SoNoMesmoSetor`. `ProcessoConcorrenciaTests` (`BancosDeMigracaoFixture`, `[Theory]` nos dois engines): `DuasConclusoesSimultaneas_SoUmaEntra`, `ConcluirASegundaEAQuartaAoMesmoTempo_AQuintaAbreUmaVez` (cada tarefa conclui uma etapa dentro de `ComCasoTravadoAsync`; no fim a etapa 5 está `Aberta` e só uma das gravações a devolveu como recém-aberta).
- [ ] **Step 3:** rodar → falham. **Step 4: Implementar** (incluindo a troca da trava das salas). **Step 5:** rodar as duas classes, `ReservaConcorrenciaTests` e `MigracoesPorEngineTests` → passam.
- [ ] **Step 6: Commit** `feat(processos): persistencia e trava do caso`.

### Task 4: modelos — casos de uso, recurso do setor e cadastro de setor

**Files:**
- Create: `src/Secco.Intranet.Application/Processos/ModeloDtos.cs`, `CriarModeloHandler.cs`, `EditarModeloHandler.cs`, `AtivarModeloHandler.cs` (ativar/desativar), `ExcluirModeloHandler.cs`, `SalvarEtapaDoModeloHandler.cs` (criar e editar), `MoverEtapaDoModeloHandler.cs`, `ExcluirEtapaDoModeloHandler.cs`, `ListarModelosDoSetorHandler.cs`, `ObterModeloHandler.cs`
- Modify: `src/Secco.Intranet.Domain/Menu/ItemMenu.cs` (`TipoDeItemMenu.Processos = 6`), `Application/Menu/CriarItemMenuHandler.cs` (um por setor, só debaixo da raiz, sem filhos, como Vencimentos), `Application/Setores/CreateSetorHandler.cs` (`HabilitarProcessos = true`), `IntranetErrors.cs` (classe `Processos`), `VerbosDeAuditoria.cs`, `IntranetApplicationExtensions.cs`
- Modify: `Web/Views/Setores/Create.cshtml` e `Menu.cshtml` (caixa e tipo "Processos"), `SetorFormViewModel`
- Test: `tests/Secco.Intranet.Tests/Unit/ModelosHandlersTests.cs`, `Unit/CriarItemMenuHandlerTests.cs`, `Integration/SetorMenuAdministracaoTests.cs`

**Interfaces (Produces):**

```csharp
public sealed record QuemAge(Guid UsuarioId, string Nome, IReadOnlySet<Guid> SetoresComEscrita, IReadOnlySet<Guid> SetoresComLeitura, bool EhAdministrador)
{
    public bool Escreve(Guid setorId) => EhAdministrador || SetoresComEscrita.Contains(setorId);
    public bool Le(Guid setorId) => Escreve(setorId) || SetoresComLeitura.Contains(setorId);
}
public sealed record EtapaDoModeloDto(Guid Id, int Ordem, string Nome, Guid SetorResponsavelId, string NomeDoSetor, int PrazoEmDias,
    string? Instrucoes, IReadOnlyList<string> Itens, IReadOnlyList<Guid> Dependencias);
public sealed record ModeloDto(Guid Id, Guid SetorId, string Nome, string? Descricao, QuemPodeAbrir QuemPodeAbrir, bool Ativo,
    IReadOnlyList<EtapaDoModeloDto> Etapas, bool PodeEditar, bool PodeAbrirCaso);
public sealed record SalvarModeloCommand(Guid? Id, Guid SetorId, string? Nome, string? Descricao, QuemPodeAbrir QuemPodeAbrir, QuemAge Quem);
public sealed record SalvarEtapaCommand(Guid ModeloId, Guid? EtapaId, string? Nome, Guid SetorResponsavelId, int PrazoEmDias,
    string? Instrucoes, IReadOnlyList<string> Itens, IReadOnlyList<Guid>? Dependencias, QuemAge Quem);
// Mover/Excluir etapa devolvem Result<IReadOnlyList<string>> com os nomes das etapas que perderam dependência.
```

`QuemAge` é montado pela Web (Tarefa 7) com `AcessoAoRecursoDoSetor.SlugsComEscritaAsync` e a leitura correspondente, convertidos em ids. Editar modelo exige `Quem.Escreve(modelo.SetorId)`; sem isso, `Processos.ModeloNotFound` (404). Setor responsável precisa existir e estar ativo (`Processos.SetorInvalido`). Excluir modelo com caso → `Processos.ModeloTemCasos` ("Este modelo já tem casos. Desative-o em vez de excluir."). Recurso desligado no menu do setor (item `Processos` inexistente ou inativo) → `ModeloNotFound`. Verbos: `processo-modelo.criar|editar|excluir`.

- [ ] **Step 1: Testes que falham**, um por regra acima, mais `Criar_NomeRepetidoNoMesmoSetor_Recusa`, `Criar_MesmoNomeEmOutroSetor_Aceita`, `SalvarEtapa_SetorInativo_Recusa`, `Excluir_ComCaso_Recusa`. Em `CriarItemMenuHandlerTests`: `Criar_Processos_DuasVezes_TipoJaExiste`, `Criar_Processos_ForaDaRaiz_PaiInvalido`. Em `SetorMenuAdministracaoTests`: `CriarSetor_ComHabilitarProcessos_NasceComONo`.
- [ ] **Step 2:** rodar → falham. **Step 3: Implementar.** **Step 4:** rodar → passam.
- [ ] **Step 5: Commit** `feat(processos): modelos de processo como recurso do setor`.

### Task 5: casos — abrir, marcar, concluir, cancelar, comentar, anexar e consultar

**Files:**
- Create: `src/Secco.Intranet.Application/Processos/CasoDtos.cs`, `AbrirCasoHandler.cs`, `MarcarItemHandler.cs`, `ConcluirEtapaHandler.cs`, `CancelarCasoHandler.cs`, `ComentarCasoHandler.cs`, `ObterCasoHandler.cs`, `BaixarAnexoHandler.cs`, `ListarPainelDeProcessosHandler.cs`, `ContarPendenciasHandler.cs`, `RelogioDeProcessos.cs`, `IAvisosDeProcesso.cs`
- Test: `tests/Secco.Intranet.Tests/Unit/CasosHandlersTests.cs`, `Integration/ProcessoFluxoTests.cs`

**Interfaces:**
- Consumes: Tarefas 1–4; `IArquivoStore.GravarAsync(stream, "processos/anexos")` e `EscreverEmAsync`; `TimeProvider`; fuso de `Intranet:Salas:FusoHorario` não serve — criar `Intranet:Processos:FusoHorario` (padrão `America/Sao_Paulo`) em `ProcessosOptions`, como `SalasOptions`.
- Produces:

```csharp
public sealed record AnexoEnviado(string NomeDoArquivo, string TipoDeConteudo, long Tamanho, Stream Conteudo);
public sealed record AbrirCasoCommand(Guid ModeloId, string? Titulo, string? Descricao, IReadOnlyList<AnexoEnviado> Anexos, QuemAge Quem);
public sealed record ConcluirEtapaCommand(Guid CasoId, Guid EtapaId, string? Comentario, IReadOnlyList<AnexoEnviado> Anexos, QuemAge Quem);
public sealed record MarcarItemCommand(Guid CasoId, Guid EtapaId, int Indice, bool Marcado, QuemAge Quem);
public sealed record CancelarCasoCommand(Guid CasoId, string? Motivo, QuemAge Quem);
public sealed record ComentarCasoCommand(Guid CasoId, string? Texto, IReadOnlyList<AnexoEnviado> Anexos, QuemAge Quem);
public sealed record CasoDto(...);          // tudo o que a página do caso mostra, com PodeCancelar, PodeComentar e, por etapa, PodeAgir e Atrasada
public sealed record PainelDeProcessosDto(IReadOnlyList<EtapaPendenteDto> ComOsMeusSetores, IReadOnlyList<CasoResumoDto> QueEuAbri,
    IReadOnlyList<ModeloParaAbrirDto> ParaAbrir);
public interface IAvisosDeProcesso        // implementado na Tarefa 6; aqui um nulo registrado com TryAdd
{
    Task EtapasAbertasAsync(CasoDeProcesso caso, IReadOnlyList<EtapaDoCaso> etapas, CancellationToken ct = default);
    Task CasoTerminadoAsync(CasoDeProcesso caso, CancellationToken ct = default);   // concluído ou cancelado
    Task EtapaAtrasadaAsync(CasoDeProcesso caso, EtapaDoCaso etapa, CancellationToken ct = default);
}
// ObterCasoHandler.HandleAsync(Guid id, QuemAge) -> Result<CasoDto>;  BaixarAnexoHandler.HandleAsync(Guid casoId, Guid anexoId, QuemAge, Stream destino) -> Result<AnexoDto>
// ListarPainelDeProcessosHandler.HandleAsync(QuemAge) -> PainelDeProcessosDto;  ContarPendenciasHandler.HandleAsync(QuemAge) -> int
```

| Regra | Resultado |
|---|---|
| Ver o caso | `Quem` abriu, ou `Escreve` no setor dono, ou `Escreve` num setor responsável de alguma etapa, ou administrador; senão `Processos.CasoNotFound` (404) |
| Abrir | Modelo ativo; `SetorDono` exige `Escreve(setor dono)`; `QualquerPessoa` aceita qualquer `Quem`; modelo sem etapas → `Processos.ModeloSemEtapas` |
| Marcar e concluir | `Escreve(etapa.SetorResponsavelId)` ou administrador; senão `CasoNotFound` se não vê, `Processos.EtapaDeOutroSetor` se vê |
| Concluir com item desmarcado | `Processos.ItensPendentes` |
| Cancelar | Quem abriu ou `Escreve(setor dono)`; motivo obrigatório |
| Estado que não permite | `Processos.CasoEncerrado` / `Processos.EtapaNaoAberta` |
| Anexo acima do limite | `Processos.AnexoGrandeDemais` |
| Painel "ParaAbrir" | Modelos ativos com etapas que `Quem` pode abrir, por setor e nome |
| "QueEuAbri" | Em andamento, e terminados há até 30 dias |

Ordem de gravação: arquivos dos anexos primeiro; depois, dentro de `ComCasoTravadoAsync`, recarregar o caso, aplicar a regra do domínio e salvar; se a regra recusar, remover os arquivos gravados. Avisos (`IAvisosDeProcesso`) só depois de salvar, fora da trava; falha no aviso é registrada em log e não desfaz nada. Verbos: `processo-caso.abrir|concluir-etapa|cancelar|comentar`.

- [ ] **Step 1: Testes que falham**: um por linha da tabela; `Abrir_FilaEParalelo_AvisaAsEtapasAbertas` (com `IAvisosDeProcesso` falso); `Concluir_AbreASeguinte_EAvisa`; `Concluir_Ultima_AvisaQuemAbriu`; `Concluir_RegraRecusa_RemoveOsArquivosGravados`; `AvisoFalha_NaoDesfazAConclusao`; `Vencimento_UsaOFusoConfigurado`; `SetorResponsavelInativo_SoAdministradorConclui`; `Desmarcar_ItemDeEtapaConcluida_Recusa`. Em `ProcessoFluxoTests` (banco real): `Onboarding_DePontaAPonta` (modelo 1→{2,3,4}, 5←{2,4}; concluir 2, 3 e 4 por setores diferentes; a 5 abre; concluir a 5 termina o caso) e `Anexo_GravadoCifradoEBaixadoSoPorQuemVe`.
- [ ] **Step 2:** rodar → falham. **Step 3: Implementar.** **Step 4:** rodar → passam.
- [ ] **Step 5: Commit** `feat(processos): casos de processo`.

### Task 6: avisos e prazos vencidos

**Files:**
- Create: `src/Secco.Intranet.Application/Processos/IPessoasComEscritaNoSetor.cs`, `AvisosDeProcesso.cs` (implementa `IAvisosDeProcesso`), `ProcessarPrazosVencidosHandler.cs`
- Create: `src/Secco.Intranet.Infrastructure/Processos/PessoasComEscritaNoSetor.cs`, `PrazosDeProcessoWorker.cs`
- Modify: `IntranetInfrastructureExtensions.cs`
- Test: `tests/Secco.Intranet.Tests/Unit/AvisosDeProcessoTests.cs`, `Integration/PrazosDeProcessoWorkerTests.cs`, `Integration/PessoasComEscritaNoSetorTests.cs`

**Interfaces:**
- Consumes: `INotificadorDeMensagens.EnviarLoteAsync(MensagemParaEnviar)`, `IDiretorioDeUsuarios.ListarDoTenantAtualAsync()` (`UsuarioDoTenant(Id, Email, Roles)`), o resolvedor de permissões do SecureGate que `IntranetWebFactory` substitui (`IPermissionResolver.ResolveAsync(tenantId, role)`), `ISetorRepository` para o slug.
- Produces: `IPessoasComEscritaNoSetor.ListarAsync(Guid setorId, CancellationToken)` → `IReadOnlyList<DestinoDaMensagem>`: usuários do tenant com alguma role que resolve `setores:write` ou a permissão de escrita do slug (`IntranetPermissoes.Setor.Write(slug)`) — a mesma regra de `PermissoesDeSetor`, para quem não está logado. Quem só tem `intranet-admin` não é avisado de todo setor: o administrador age em qualquer caso, mas não recebe o sino de etapas que não são dos setores dele. Resultado das roles em cache durante uma chamada.

Mensagens (canal `in-app` só; `Origem = "processos"`; link `/processos/casos/{id}`):

| Evento | Título | Resumo |
|---|---|---|
| Etapa abre | `Etapa aberta: {etapa}` | `{título do caso} — prazo até {VenceEm}` |
| Etapa atrasa | `Etapa atrasada: {etapa}` | `{título do caso} — venceu em {VenceEm}` |
| Caso concluído | `Processo concluído: {título}` | `{modelo}` |
| Caso cancelado | `Processo cancelado: {título}` | `{motivo}` |

Sem `Intranet:Notificacao:HubUrl`, o notificador já existente não envia; nada muda aqui. O worker copia `VencimentosWorker` (tenants do catálogo, escopo por tenant, `ExecutarUmCicloAsync` interno para testes), intervalo `Intranet:Processos:IntervaloEmMinutos` (padrão 60); cada etapa vencida avisa uma vez e grava `AvisoDeAtrasoEnviado` dentro de `ComCasoTravadoAsync`.

- [ ] **Step 1: Testes que falham**: `EtapaAberta_AvisaQuemEscreveNoSetor_SemQuemSoLe`, `CasoConcluido_AvisaSoQuemAbriu`, `Textos_SeguemATabela`, `NotificadorFalha_SoRegistraLog`; `PessoasComEscrita_RolesDoSetorEGlobais` (com resolvedor falso); `Worker_EtapaVencida_AvisaUmaVez_EOutroTenantSegue`.
- [ ] **Step 2:** rodar → falham. **Step 3: Implementar** e trocar o `IAvisosDeProcesso` nulo pelo real. **Step 4:** rodar → passam.
- [ ] **Step 5: Commit** `feat(processos): avisos e prazos vencidos`.

### Task 7: telas do modelo no setor

**Files:**
- Create: `src/Secco.Intranet.Web/Controllers/ProcessosDoSetorController.cs` (`/{slug}/processos`), `Web/Processos/QuemAgeDaRequisicao.cs`, `Models/Processos/*.cs`, `Views/Setor/Processos.cshtml`, `ModeloForm.cshtml`, `EtapaForm.cshtml`
- Test: `tests/Secco.Intranet.Tests/Integration/ProcessosDoSetorTelasTests.cs`

**Interfaces (Produces):** `QuemAgeDaRequisicao.MontarAsync(ClaimsPrincipal, CancellationToken)` → `QuemAge` (Web, escopo da requisição: `AcessoAoRecursoDoSetor.SlugsComEscritaAsync` e a leitura correspondente convertidos em ids por `SearchSetoresHandler`; administrador por `AcessoAdministrativo.SomenteIntranetAdmin`; no modo aberto de desenvolvimento, administrador e o id de desenvolvimento que `SalasController` usa). A Tarefa 8 usa a mesma peça.

Rotas: `GET /{slug}/processos` (modelos do setor; leitor vê e abre caso quando pode; escritor vê "Novo modelo"), `GET|POST /{slug}/processos/novo`, `GET /{slug}/processos/{id}` (modelo com as etapas, subir/descer, editar, excluir etapa, "Nova etapa", ativar/desativar, excluir modelo), `GET|POST /{slug}/processos/{id}/editar`, `GET|POST /{slug}/processos/{id}/etapas/nova`, `GET|POST /{slug}/processos/{id}/etapas/{etapaId}/editar`, `POST .../etapas/{etapaId}/mover` (`direcao=subir|descer`), `POST .../etapas/{etapaId}/excluir`, `POST /{slug}/processos/{id}/ativar|desativar|excluir`. Recurso resolvido pela árvore como Vencimentos (`ResolverTipoAsync`, tipo `Processos`); inexistente → 404. Formulário da etapa: setor responsável (lista dos setores ativos), prazo, instruções, itens (um por linha numa `textarea`), dependências (caixas com as etapas anteriores, a anterior marcada na etapa nova). Mover ou excluir que retire dependência mostra, pela mensagem de feedback: "As etapas X e Y perderam dependências; confira." Confirmação de exclusão por `data-confirmar`.

- [ ] **Step 1: Testes que falham**: `Lista_LeitorVeSemNovoModelo_EscritorVeNovo`, `RecursoDesligado_404`, `CriarModeloEEtapas_PelaTela`, `EtapaNova_JaVemComAAnteriorMarcada`, `MoverEtapa_QueRetiraDependencia_AvisaNaTela`, `Excluir_ModeloComCaso_MostraOrientacao`, `OutroSetor_EditarModelo_404`, `Telas_SemEstiloNemScriptEmbutido`.
- [ ] **Step 2:** rodar → falham. **Step 3: Implementar.** **Step 4:** rodar → passam.
- [ ] **Step 5: Commit** `feat(processos): telas dos modelos no setor`.

### Task 8: item "Processos", painel e página do caso

**Files:**
- Create: `src/Secco.Intranet.Web/Controllers/ProcessosController.cs` (`/processos`), `Views/Processos/Index.cshtml`, `Abrir.cshtml`, `Caso.cshtml`
- Modify: `CatalogoDeItensDoMenuPrincipal.cs` (`ChaveProcessos = "processos"`), `IntranetNavigation.cs` (entrada depois de Salas, ícone `bi-diagram-2`, `MostrarProcessos` e `ContagemDeProcessos` no `NavigationRequest`), `NavigationViewComponent.cs`, `MenuController.cs` (tela de ordem), o `NavigationItemModel` e os dois temas para mostrar a contagem (`sc-nav__contagem`)
- Modify: CSS `sc-processos*` nos dois `_components.scss`, `theme.css` reconstruído
- Test: `tests/Secco.Intranet.Tests/Unit/NavegacaoETemaTests.cs`, `Integration/ProcessosTelasTests.cs`, `Integration/SlugsReservadosTests.cs`

Rotas: `GET /processos` (as três listas da spec, atrasadas primeiro com o rótulo "Atrasada", depois por vencimento), `GET|POST /processos/abrir/{modeloId}` (título, descrição, anexos `multipart/form-data`), `GET /processos/casos/{id}`, `POST /processos/casos/{id}/etapas/{etapaId}/itens/{indice}` (`marcado=true|false`, um formulário por item), `POST .../etapas/{etapaId}/concluir` (comentário e anexos), `POST /processos/casos/{id}/comentar`, `POST /processos/casos/{id}/cancelar` (motivo, `data-confirmar`), `GET /processos/casos/{id}/anexos/{anexoId}` (download com `Content-Disposition: attachment`). Item do menu visível para qualquer pessoa logada (ou modo aberto), com a contagem de `ContarPendenciasHandler` quando maior que zero. A contagem do menu não pode derrubar a página: falha no handler = sem contagem, com log.

Página do caso: cabeçalho (título, modelo, quem abriu e quando, estado, motivo se cancelado), etapas na ordem com estado (Aguardando — "depende de: …"; Aberta — vence em, "Atrasada" quando for; Concluída — por quem, quando, comentário e anexos; Cancelada), instruções renderizadas em Markdown, itens (marcáveis só por quem pode agir), "Concluir etapa" desabilitado com a explicação enquanto houver item desmarcado, comentários e anexos do caso, "Cancelar processo" para quem pode.

- [ ] **Step 1: Testes que falham**: `NavegacaoETemaTests`: `Processos_DepoisDeSalas_ComContagem`, `Processos_ContagemZero_SemNumero`. `SlugsReservadosTests`: `Processos_EhSlugReservado`. `ProcessosTelasTests`: `Painel_PessoaSemSetor_SoAbriEAbrir_SemErro`, `Painel_AtrasadaPrimeiro`, `AbrirConcluirAteOFim_PelaTela`, `Caso_QuemNaoEnvolvido_404`, `Caso_EscritorDeOutraEtapa_VeMasNaoAgeNaQueNaoESua`, `Concluir_ComItemDesmarcado_MostraErro`, `Cancelar_PorQuemAbriu`, `Anexo_DownloadSoParaQuemVe`, `Telas_SemEstiloNemScriptEmbutido`.
- [ ] **Step 2:** rodar → falham. **Step 3: Implementar**; `npm ci && npm run build` nos dois temas. **Step 4:** rodar → passam, junto com `MenuOrdemAdministracaoTests` e `MenuItemExtraTests`.
- [ ] **Step 5: Commit** `feat(processos): painel, item do menu e pagina do caso`.

### Task 9: testes de tela, documentação e fechamento

**Files:**
- Create: `tests/Secco.Intranet.Tests/Ui/ProcessosTelaTests.cs` (fixture com dois setores, um modelo 1→{2,3}, 4←{2,3} e um caso aberto)
- Modify: `CHANGELOG.md`, `docs/roadmap.md`, `docs/guia-de-deploy.md` (`Intranet__Processos__FusoHorario`, `Intranet__Processos__IntervaloEmMinutos`), estado da spec

- [ ] **Step 1: Testes de tela** (`[UiTheory]` nos dois temas; `Expect(...).ToHaveURLAsync`, nunca `WaitForURLAsync`): `Caso_MarcarItensEConcluir_AbreAProxima`, `EditorDoModelo_SemJavaScript_CriaEtapaComDependencias`, `Celular_PaginaDoCasoEPainel_SemRolagemHorizontal`, `Telas_SemViolacaoDeCsp`.
- [ ] **Step 2:** `SECCO_UI_TESTS=1 dotnet test tests/Secco.Intranet.Tests --filter "FullyQualifiedName~ProcessosTelaTests"` → passam.
- [ ] **Step 3: Documentação.** CHANGELOG em `[Não lançado]`: "Motor de processos" e "Quebras — Motor de processos" (migration `MotorDeProcessos`; tipo de item de menu `Processos`; slug e chave `processos` reservados; classes `sc-processos` e `sc-nav__contagem` no tema; parâmetros novos em `NavigationRequest`/`NavigationItemModel`; `TravaDeSala` virou `TravaDeLinha`). Roadmap: Fase 3, itens do motor e da notificação de pendentes marcados; onboarding como processo fica como "a cadastrar pela tela"; adiantadas as etapas paralelas por dependência da v2. Estado da spec: entregue.
- [ ] **Step 4: Suíte completa** com e sem os testes de tela → passam; `git status` limpo depois do `npm run build`.
- [ ] **Step 5: Commit** `docs(processos): changelog, roadmap e testes de tela do motor de processos`.
