# 01 — Auditoria de Arquitetura

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 (C# / WPF / .NET 10) — commit `e1cadad` (main) · **Data:** 2026-12-11
**Escopo:** organização de camadas, acoplamento, composição, fluxo de dependências, padrões adotados, aderência do diagrama (mermaid anexo) à implementação.
**Método:** leitura integral do código-fonte (`src/`), do grafo de dependências entre projetos e do esquema de composição em `App.OnStartup`; confronto com o diagrama mermaid anexado pelo solicitante e com `docs/ARQUITETURA.md`.

---

## 1. Veredito

**Arquitetura adequada e coerente para um aplicativo desktop monolítico de uso pessoal.** Separação em três camadas respeitada no essencial, regras de negócio concentradas em `Services` (não nas Views), persistência isolada em `Data`, transações ACID reais, e um documento de arquitetura (`docs/ARQUITETURA.md`) que descreve a implementação real — incomum e positivo. Não há superengenharia (sem DI container, sem mediator) e isso é **decisão correta para o tamanho do código** (~4,8 mil linhas de `.cs` em `src/` + ~2,0 mil de XAML).

**Nota: 7,5/10.** As perdas concentram-se em acoplamento por serviço estático (`App.Servicos`), vazamento da camada de dados para a UI (constantes de `Database` usadas em Views) e ausência de inversão de dependência (repositórios concretos), o que limita testabilidade da UI e evolução futura.

## 2. O que o diagrama mermaid anexo acerta (e o que omite)

O diagrama (gitingest + gitdiagram, com links para o GitHub) está **estruturalmente correto**:

- Fluxo `View → Servicos → Repositories → Database` fiel ao código (`Servicos.cs`, `RepositoryBase.cs`, `Database.cs`).
- `BackupService` e `AtualizacaoService` como suporte fora do caminho de escrita — correto.
- `DashboardView` lê serviços e formatação — correto (`DashboardView.xaml.cs:24-45`).

Omissões/imprecisões do diagrama anexo:

| # | Omissão | Impacto |
|---|---------|---------|
| M1 | `PagamentoPessoalService`/`APagarView` existem e não aparecem (o diagrama é de uma versão ≤ 3.4) | Baixo — desatualizado, não incorreto sobre o que mostra |
| M2 | `cartao_pagamento` (tabela de pagamentos do cartão) e o fluxo de estorno (`TransacaoService.ExcluirTransacao` usado por cartão/empréstimo/estorno) não aparecem | Oculta o acoplamento mais delicado do domínio |
| M3 | Vínculo `transacao_id` (cartão/empréstimo → movimentação) — a invariante de integridade central — não é representado | Leitores subestimam o risco do achado FUNC/BD-01 |
| M4 | `PagamentoCartaoRepository`, `PagamentoPessoalRepository` ausentes | Baixo |
| M5 | Nenhum nó para `Tests` (a suíte é parte da arquitetura de fato) | Baixo |

## 3. Pontos fortes verificados

1. **Composição explícita em um único lugar** (`App.OnStartup`, `App.xaml.cs:80-118`): banco → repositórios → serviços → `Servicos` → janela. Nenhum `new` de serviço espalhado nas Views.
2. **Regra de dependência respeitada**: `Views → Services → Data → Models`; `Data` não referencia `Services`; `Services` não referencia `Views`. Nenhum ciclo de namespace.
3. **Transações SQL reais nos fluxos compostos** (`Database.EmTransacao`, reentrante): aplicação/resgate de meta, edição com estorno, exclusão com reversão, pagamento de parcela, transferência entre carteiras — todos atômicos, com rollback comprovado por testes (`Atualizar_ComValidacaoFalha_FazRollbackCompleto`, `AtualizacaoComposta_FalhaNaSegundaEtapa_RollbackTotal`).
4. **Fronteiras de leitura claras**: Views nunca executam SQL; todo acesso passa por repositórios. `Subquery`/`WHERE` dinâmico montado só com constantes internas, com comentário explícito (`RepositoryBase.cs:36-37`).
5. **Modelos ricos o suficiente**: `Meta`, `CompraCartaoCredito` carregam as regras de cálculo (ex.: `ValorUltimaParcelaCentavos` absorve resíduo) — regras no domínio, não na UI.
6. **Bootstrapping idempotente**: `Initialize()` cria/migra em transação; seguro para rodar a cada start.
7. **Recursos de tema e ícones atrás de fachadas** (`TemaManager`, `Icones`), com cache e `Freeze()`.

## 4. Constatações

### ARQ-01 (Média) — Acoplamento global via `App.Servicos` (service locator estático)
Todas as Views e diálogos fazem `private readonly Servicos _servicos = App.Servicos!;` (ex.: `TransacoesView.xaml.cs:15`, `DashboardView.xaml.cs:12`). O operador `!` mascara a janela de corrida: se um diálogo fosse instanciado antes de `App.Servicos` ser atribuído, `NullReferenceException` em runtime. Hoje a ordem de inicialização impede o caso, mas a invariante é implícita. Consequências práticas: impossível instanciar Views em teste sem subir o `App` completo; e qualquer tela nova "herda" o acoplamento global.
**Recomendação:** injetar `Servicos` por construtor nas Views (a construção já é manual em `MainWindow`/`AoNavegar`) ou, no mínimo, inicializar `App.Servicos` antes de qualquer `InitializeComponent()` dependente. Esforço baixo; ganho real de testabilidade.

### ARQ-02 (Média) — Views vazam para a camada de dados
`Database.CarteiraBancoId` / `CarteiraDinheiroFisicoId` (constantes de `SlinkyFinance.Data`) são referenciadas diretamente por Views e diálogos (`DashboardView.xaml.cs:29-30`, `TransacoesView.xaml.cs:74`, `CartoesView` via linhas, `TransferenciaDialog.xaml.cs:22-23`, `TransacaoDialog.xaml.cs:57`, `CartaoDialog.xaml.cs:47`, `PagamentoPessoalDialog.xaml.cs:99`). A UI conhece detalhes de persistência (GUIDs fixos do seed). Se as carteiras padrão mudarem, 6+ arquivos precisam mudar.
**Recomendação:** expor `CarteiraService.CarteiraPadraoId()`/`CarteiraDinheiroId()` e usar só o serviço nas Views.

### ARQ-03 (Média) — Diálogos chamam `Servicos.Db.EmTransacao` diretamente
`CarteirasDialog.xaml.cs:38-42` envolve a atualização das duas carteiras em `_servicos.Db.EmTransacao(...)`. A UI está orquestrando transação de banco — responsabilidade da camada de serviço. O caso nasceu de um bug real (AUD-004, atualização parcial) e a correção está na camada errada.
**Recomendação:** mover o par `AtualizarSaldoInicial` para um método de serviço (ex.: `CarteiraService.AtualizarSaldosIniciais(banco, dinheiro)`) transacional; a View chama um único método.

### ARQ-04 (Baixa) — Sem inversão de dependência (interfaces) nos repositórios
`TransacaoService` → `TransacaoRepository` concreto; `CartaoCreditoService` → 4 repositórios concretos. Testes usam SQLite real em pasta temporária (`TestApp`) — estratégia legítima e eficaz (ela **detecta** o que mocks não detectariam, ex.: SQL inválido, FTS), mas significa que não há como testar serviços sem I/O, e que a fronteira "contrato" não existe no compilador. Dado o custo-benefício atual (suíte rápida, ~35 s), aceitável; registrar como dívida consciente. Não introduzir interfaces só por cerimônia.

### ARQ-05 (Baixa) — Duplicação de listas de categorias na UI
`TransacaoDialog.xaml.cs:14-20` redefine `CategoriasEntrada`/`CategoriasSaida`, duplicando `Categoria.CategoriasValidas()` (`Models/Categoria.cs`) — a fonte canônica usada pelo serviço. Divergência futura = bug de validação (a UI oferece, o serviço recusa, ou vice-versa). **Recomendação:** a UI deve derivar as listas de `Categoria.CategoriasValidas(tipo)`.

### ARQ-06 (Baixa) — `Views` conhecem detalhes de persistência de esquema
`EmprestimoDialog`, `CartaoDialog` etc. conhecem `TransacaoId`, `ParcelasPagas` — aceitável (são DTOs de domínio `Models/`), mas os modelos são records anêmicos expostos diretamente; não é um problema neste porte.

### ARQ-07 (Info) — Código morto/API não utilizada
`TransacaoService.CalcularSaldoDisponivelCentavos()` (`TransacaoService.cs:144`) não tem chamadores. Candidato a remoção.

### ARQ-08 (Info) — `Database` é `sealed` com conexão única compartilhada
Conexão única + `busy_timeout=5000` + mutex de instância única — coerente para desktop mono-usuário. Não escala para múltiplas threads escritoras (UI + background); hoje não há escritores em background. Documentar como restrição deliberada.

## 5. Fluxo de dados e consistência (o que o diagrama não mostra)

```
View → Service → Repository → Database (SQLite, 1 conexão, WAL)
                 │
                 └─ EmTransacao: tudo-ou-nada (metas, cartão, estornos)
```

Pontos de atenção estrutural:
- **Vínculos cruzados sem FK**: `compra_cartao_credito.transacao_id`, `emprestimo.transacao_id`, `cartao_pagamento.transacao_id` → `transacao.id` **sem** `FOREIGN KEY`. A consistência depende exclusivamente de código de aplicação — e há um caminho de exclusão (tela de Transações) que o ignora (ver FUNC-01/BD-03: órfãos comprovados em teste). Este é o maior achado arquitetural: **o invariante "toda movimentação vinculada tem origem íntegra" não é protegido nem por FK nem por verificação no único ponto de exclusão**.
- **FTS5 como índice secundário** mantido por triggers — bom acoplamento zero com a aplicação.

## 6. Aderência a boas práticas

| Prática | Situação |
|---|---|
| Separação de camadas | Adequada (ressalvas ARQ-02/03) |
| Injeção de dependência manual | Presente (construtor), sem container — adequado |
| Single Responsibility | Boa nos Services; `TransacaoService` acumula regras de meta + transação (aceitável pelo tamanho) |
| DRY | Violações locais (ARQ-05, `VencendoEmAte(7, …)` literal em 3 telas, `CategoriasValidas` duplicado) |
| YAGNI | Respeitado (sem abstrações especulativas) |
| Tratamento de erros | Consistente nas bordas (telas capturam `ArgumentException` como erro de usuário; `App.xaml.cs` loga e encerra em falha fatal) |

## 7. Recomendações priorizadas

1. **[P1]** Corrigir o caminho de exclusão de transação vinculada (ver 07-FUNCIONAL, achado FUNC-01) — decisão de arquitetura: bloquear na UI com mensagem clara, ou estornar em cascata no serviço. Envolve também `cartao_pagamento.transacao_id`.
2. **[P2]** Extrair `ICarteiraPadrao`/constantes de carteiras para um único ponto (`Servicos` ou `CarteiraService`) e remover usos de `Database.Carteira*Id` das Views (ARQ-02).
3. **[P2]** Mover a transação de `CarteirasDialog` para `CarteiraService.AtualizarSaldosIniciais` (ARQ-03).
4. **[P3]** Eliminar duplicação de categorias na UI (ARQ-05); remover `CalcularSaldoDisponivelCentavos` (ARQ-07); extrair constante `DiasAlertaVencimento = 7`.
5. **[P3]** Documentar no `ARQUITETURA.md` a regra "Views nunca chamam `Database`" e adicioná-la como teste de arquitetura (ex.: teste que varre `.cs` de `Views/` proibindo `using SlinkyFinance.Data` — mesmo padrão do `ConsistenciaProjetoTests`).

## 8. Conclusão

Arquitetura pequena, honesta e consistente com o porte; o mermaid anexo é um bom mapa de leitura, mas subestima o acoplamento por vínculos `transacao_id` — que é onde mora o risco real. Nenhuma reestruturação radical é necessária; as correções são pontuais e baratas.
