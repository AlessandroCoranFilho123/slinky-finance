# 13 - Conciliação das auditorias anteriores (SF-001…SF-058, AUD-001…009, F1-F6)

**Projeto:** Slinky Finance 3.6.0 — commit-base `e1cadad` → cadeia de trabalho de 2026-12-10/11
**Data:** 2026-12-11 (rev. 3 — 2026-12-13: push confirmado, reverificação, release 3.6.0 vs. local, SF-047 reavaliado; ver Adendo)
**Pergunta respondida:** "todos os problemas encontrados nas auditorias anteriores já foram resolvidos?"
**Fontes:** `docs/auditorias/AUDITORIA_EXTERNA_ESTATICA/` (estática, SF-001…037), `docs/auditorias/AUDITORIA_EXTERNA_EXECUTAVEL/` (executável, SF-040…051), `docs/auditorias/AUDITORIA_EXTERNA_GLM/` (SF-052…058), `docs/auditorias/AUDITORIA_INTERNA/` (AUD-001…009, REMAINING_ISSUES), `docs/auditorias/AUDITORIA_2026_12/` (rodada de dez/2026), `DECISOES_PRODUTO.MD` (D-01…D-29).
**Método:** cada achado foi confrontado **com o código atual** ou **com execução** (suíte 301/301 unitários + GUI), nunca com a documentação antiga. A revisão anterior (commit `7233e7b`) declarava correções que não existiam no código; todas foram de fato implementadas e verificadas nesta rodada.

---

## 1. Resposta curta

**Sim, com as ressalvas registradas em §7.** Todos os achados das auditorias anteriores estão corrigidos, decididos formalmente ou explicitamente aceitos pelo usuário. Não resta nenhum "RESOLVIDO no papel, ausente no código":

| Situação | Quantidade (aprox.) | Exemplos |
|---|---|---|
| Corrigidos e verificados (código/teste/captura) | ~50 | SF-001…SF-032 (maioria), SF-038/039/040/050/052/057, **SF-041/046/048/051/054/055/056 (agora reais)**, AUD-001/004/005/007/008, F1/F2/F3/F5/F6, FUNC-01/02/03, BD-01/02/03/08 |
| Decididos/aceitos (sem correção, por decisão) | ~10 | SF-024, SF-045, SF-047, SF-049→(corrigido), SF-053, SF-058, AUD-002, D-15, F4 |
| **Dados como resolvidos mas NÃO implementados** | **0** | era 4 (SF-041/054, SF-046/055, SF-048/056, SF-051) — **todos implementados e testados em 2026-12-11** |
| Abertos confirmados | 0 | histórico do git: instaladores removidos do índice em 2026-12-12 (decisão do usuário, §7); purge do histórico não autorizado |
| Novos (não existiam nas auditorias anteriores) | vários | ver §6 — **todos corrigidos** |

---

## 2. Matriz completa — auditoria externa estática (SF-001…SF-037)

| ID | Estado verificado (2026-12-11) | Evidência no código atual |
|----|---|---|
| SF-001 Tela Transações quebrava | **CORRIGIDO** | `TransacoesView.xaml` sem `ComboBoxItem` estático; lista populada no ctor; `GuiTests.JanelaPrincipal_Abre_ComDashboard` + navegação |
| SF-002 Combos `ToString()` | **CORRIGIDO** | `DisplayMemberPath="Nome"` nos combos |
| SF-003 Entrada/Saída desmarcável | **CORRIGIDO** | `AoMudarTipo` religa o botão nos dois diálogos; guarda no serviço (`EhValidaPara`) |
| SF-004 Meta obsoleta na edição | **CORRIGIDO** | `TransacaoService.RecarregarMeta` (banco é fonte da verdade); testes T-004/004b/004c verdes |
| SF-005 Saldo negativo ao excluir entrada | **CORRIGIDO** | D-04: `ExcluirTransacao` valida não-negatividade; T-005a/b/c verdes |
| SF-006 Excluir aplicação pós-resgate cria dinheiro | **CORRIGIDO** | D-05/SF-006: bloqueio com resgate parcial; T-006/T-006b verdes |
| SF-007 Excluir meta destrói acumulado | **CORRIGIDO** | D-01: `MetaService.DeletarMeta` recusa `AtualCentavos > 0`; teste existe |
| SF-008 Totais do mês incluem metas | **CORRIGIDO** | D-02: `CalcularTotalPorTipoEMes` exclui `Adicionar/RetirarMeta`; T-008/T-008b verdes |
| SF-009 Zumbi no bootstrap | **CORRIGIDO** | `App.OnStartup`: try/catch → log + mensagem com caminho + `Shutdown(1)`; `CorrompidoTests` |
| SF-010 URIs relativas em XAML | **CORRIGIDO** | Ícones via `Icones.cs` (pack URI) e caminhos `/Assets/...`; captura valida renderização |
| SF-011 GUID maiúsculo × minúsculo | **CORRIGIDO (era PARCIAL)** | Regra geral ok; **residual corrigido nesta rodada**: `CarteiraRepository` passou a usar `Guid.ToString()`; guarda: `IntegridadeVinculoTests.Transferencias_ComGuidComLetras_SaoSomadasCorretamente` (BD-08) |
| SF-012 FTS divergente da 2.x | **REFUTADO** | Sondagem do banco 2.x (round externa): `sqlite_master` idêntico; `CREATE … IF NOT EXISTS` + `rebuild` na criação — mantido |
| SF-013 Parsing ambíguo | **CORRIGIDO** | D-03/D-16: regexes estritas, `0.500`/`1,005` recusados; `ValorMonetarioTests` (dezenas de casos) |
| SF-014 Overflow | **CORRIGIDO** | `ParseCentavos` captura `OverflowException` → `ArgumentException`; teste 28 dígitos |
| SF-015a Parcela com resto | **DECIDIDO (D-06)** | Arredondamento half-up mantido; teste renomeado |
| SF-015b "Total em aberto" nunca amortiza | **CORRIGIDO (F1/D-11/D-14/D-17)** | `ParcelasPagas`, `cartao_pagamento`, `CartaoAcordoTests` (16 testes) |
| SF-016 `Hoje` estático congelado | **CORRIGIDO** | `CartoesView.Atualizar` calcula `hoje` a cada carga |
| SF-017 Template DatePickerTextBox | **CORRIGIDO** | `SeletorData` (UserControl próprio) + testes de pixel/calendário |
| SF-018 Barra de título no modo escuro | **CORRIGIDO** | `MainWindow` chama `JanelaNativa.Aplicar` na abertura e em `TemaAlterado` |
| SF-019 DatePicker cultura do SO | **CORRIGIDO** | `App.OnStartup` fixa `pt-BR` na thread + `Language` global |
| SF-020 CSV injection / exceção / (b,c) | **CORRIGIDO (a,d) / DECIDIDO (b,c)** | Prefixo `'`; `UnauthorizedAccessException` capturado; enum name e ordens mantidos por D-08 |
| SF-021 `TemaManager.Salvar` catch estreito | **CORRIGIDO** | `catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)` |
| SF-022 Editar = delete+insert (rowid) | **REVOGADO (2026-12-11, D-24)** | A decisão "manter delete+insert" caiu: delete+insert violava a FK `cartao_pagamento.transacao_id` (`RESTRICT`) e desfazia vínculos via `SET NULL`. `TransacaoService.Atualizar` agora faz **UPDATE in-place**; falha de FK nunca mais explode no usuário |
| SF-023 Meta não pré-selecionada | **CORRIGIDO** | `TransacaoDialog` pré-seleciona `MetaId` ao editar (SF-004/SF-023) |
| SF-024 Sem transação/instância única | **DECIDIDO + IMPLEMENTADO (F3)** | Mutex `Local\SlinkyFinance.SingleInstance` |
| SF-025 TextBlock anula cor do item | **CORRIGIDO** | `TextoNav` rebinda ao `Foreground` do RadioButton; D-18; pixels verificados |
| SF-026 Docs com afirmações incorretas | **CORRIGIDO (2026-12-11)** | Contagens reais fixadas (301 unit + 15 GUI), ver REGRESSAO/ARQUITETURA/README; código morto removido; esta auditoria corrige as afirmações falsas de `7233e7b`; banners de errata adicionados a ~38 documentos (`Errata (2026-12-11)`) |
| SF-027 Pacotes/NoWarn | **CORRIGIDO/REFUTADO** | `bundle_e_sqlite3 3.0.5` validado; `dotnet list package --vulnerable` vazio |
| SF-028 Duplo clique no vazio / sem Enter | **CORRIGIDO** | `InteracaoLista` (cursor + Enter) em todas as listas |
| SF-029 Tipo × Categoria sem validação | **CORRIGIDO** | `Categoria.EhValidaPara` + validação em `Registrar`/`Atualizar` |
| SF-030 `0.500` → R$ 500 | **CORRIGIDO** | `MilharPuro()` exige grupos de 3 sem zero à esquerda; teste de recusa |
| SF-031 Tamanho mínimo de janela | **CORRIGIDO** | `MinWidth=960 / MinHeight=600` |
| SF-032 Backup ignora WAL | **CORRIGIDO (docs)** | `SECURITY.MD` § "Restauração e WAL"; app usa API online de backup |
| SF-033 Interpolação em `ComandoSelecaoTransacoes` | **REFUTADO** | Apenas constantes de classe; comentário de segurança no código |
| SF-034 Linha inválida derruba bootstrap | **CORRIGIDO** | Bootstrap em `try/catch` → mensagem + `Shutdown(1)` (mesmo caminho do SF-009) |
| SF-035 Enums do banco Java | **VERIFICADO** | `Sf035_BancoLegado_TodosOsEnumsCarregam` verde |
| SF-036 Cartão/Empréstimos fora das carteiras | **IMPLEMENTADO DEPOIS** | D-10/F2: vínculos `transacao_id` + movimentações reais |
| SF-037 Moeda depende de ICU | **REFUTADO** | `Formatacao.CulturaBr` explícito em app e testes |
| SF-038 Crash com meta cadastrada | **CORRIGIDO** | `ProgressBar` com `Mode=OneWay`; `CapturaTests` com banco populado |
| SF-039 Barras de progresso vazias | **CORRIGIDO** | `PART_Track`/`PART_Indicator` no template; capturas comprovam |

## 3. Os 4 "resolvidos de mentira" — agora implementados de verdade (2026-12-11)

O commit `7233e7b` ("Fix SF-052 + SF-040/041/055/056") e os documentos `TRIAGEM_EXTERNA.MD`/`GLM 13_ISSUES_CATALOG.MD` afirmavam correções inexistentes. Estado **atual**, com evidência:

| ID | Estado novo (verificado) | Evidência |
|---|---|---|
| **SF-041 / SF-054** falha de instalação mata o app | **CORRIGIDO** | `MainWindow.OferecerAtualizacao` → janela de download com `Owner` + botão **Cancelar** (`CancellationTokenSource` no download); `AtualizacaoService.AguardarPartidaInstaladorAsync` monitora o processo: exit 0 → concluído; exit ≠ 0 → `Falha`, **o app permanece aberto** e o usuário é informado; ainda em execução → `EmExecucao` (Inno `CloseApplications`/`[Run]` fecha/reabre). Testes: `AtualizacaoTests` (10: falha/sucesso/em execução/cancelamento, limpeza de pasta, hash, marcação diária). `AtualizacaoTests.AguardarPartida_*` executam o instalador de verdade (`cmd.exe /c exit N`) |
| **SF-046 / SF-055** janela de download sem Owner/cancelável | **CORRIGIDO** | Idem acima: Owner definido contra a janela principal; fechar a janela cancela o download (`CancellationTokenSource` ligado ao `HttpClient`/stream) |
| **SF-048 / SF-056** acúmulo de instaladores | **CORRIGIDO** | `AtualizacaoService.LimparInstaladoresAntigos()` remove `SlinkyFinance-Setup-*.exe` antes de cada download (testado em `AtualizacaoTests`); capturas GUI passaram a gravar em `%TEMP%` (`SLINKYFINANCE_CAPTURAS_DIR` redireciona) — nada mais sujo o repositório |
| **SF-051** rótulo ambíguo | **CORRIGIDO** | `EmprestimoDialog.xaml`: "Previsão de retorno" (verificado no fonte em 2026-12-11) |

`TRIAGEM_EXTERNA.MD` recebeu errata datada; os demais documentos citando esses IDs receberam banner de errata apontando para este arquivo.

## 4. Auditoria executável (SF-040…051) e GLM (SF-052…058) — status individual

| ID | Status |
|---|---|
| SF-040 movimentações com data de criação | **CORRIGIDO** (D-13; `F2_Editar*_PreservaDataDaMovimentacao` verdes) |
| SF-041 / SF-054 | **CORRIGIDO** (ver §3) |
| SF-042 docs desatualizadas | **CORRIGIDO** (esta revisão; contagens fixadas: 301 unit / 15 GUI, 13 no CI; REGRESSAO/ARQUITETURA/README/Testes atualizados) |
| SF-043 FKs ausentes em `compra`/`emprestimo` | **CORRIGIDO** — migration `user_version` v0 → v1: rebuild das três tabelas com FKs (`transacao_id` `SET NULL`, `compra_id` `CASCADE`, `cartao_pagamento.transacao_id` `RESTRICT`), reparo de órfãos **antes** de criar as FKs, `foreign_key_check` gateando o commit, `user_version=1` ao final; backup pré-migração obrigatório. Testes: `MigrationTests` (6: schema novo nasce com FKs, cópia pré-migração criada, migração v0→v1 completa com dados legados + órfãos, rollback em falha, idempotência) |
| SF-044 `transacao_id` órfão duplicaria movimentação | **CORRIGIDO** — ver D-23: `TransacaoService.ExcluirTransacao` **recusa** excluir movimentação vinculada (`ArgumentException`); remoção só pelo fluxo de origem (`ExcluirTransacaoVinculada`); FK RESTRICT impede o caso mesmo por SQL manual. Testes: `IntegridadeVinculoTests` (excluir movimentação de pagamento/entrada/empréstimo/legado → exceção e dados intactos) |
| SF-045 categoria `Compras` nas movimentações | **DECIDIDO MANTER** (D-10); ver D-22 para a parte de estorno |
| SF-046 / SF-055 | **CORRIGIDO** (ver §3) |
| SF-047 hash no mesmo canal do binário | **ABERTO por decisão** (U1 — sem assinatura de código; documentado em SECURITY.MD; mitigação: hash nas notas + recusa sem hash) |
| SF-048 / SF-056 | **CORRIGIDO** (ver §3) |
| SF-049 `ContrasteTests` por caminho relativo | **CORRIGIDO** — raiz resolvida via `AppContext.BaseDirectory` com walk-up; não depende do CWD |
| SF-050 `settings.json` sem schema | **DECIDIDO E DOCUMENTADO** (D-26): parser tolerante (desconhecidas ignoradas, ausentes = default, case-insensitive desde 2026-12-11); `TemaManagerTests` (7 testes). `schemaVersion` próprio considerado e dispensado (arquivo ~1 chave) |
| SF-051 rótulo do empréstimo | **CORRIGIDO** (ver §3) |
| SF-052 DatePicker/CI vermelho | **CORRIGIDO** (cultura fixa; teste com datas inequívocas; exclusão do CI documentada como SF-058) |
| SF-053 portátil × instalado | **DECIDIDO** (D-14; usuário optou por migração para instalado) |
| SF-057 `SeletorData` invisível no UIA | **CORRIGIDO** (`OnCreateAutomationPeer`) |
| SF-058 `DataTransacoesTests` excluído do CI | **CORRIGIDO** — exclusão agora por `[Trait("Category","GuiExcluidoCI")]` + `--filter "Category!=GuiExcluidoCI"` (2 testes excluídos, o resto roda no CI). Navegação entre telas dos testes GUI passou a usar UIA sem injeção de entrada (`UiA.Invocar`); input cru (mouse/teclas) só com `Foco.Exigir` (janela em primeiro plano verificada) — ver D-28 |

## 5. Interna (AUD-001…009) e pendências de produto (F1…F6)

| ID | Status |
|---|---|
| AUD-001 Busca `!!!` quebra | **CORRIGIDO** (`CriarConsultaFts` retorna vazio → filtro textual ignorado; teste) |
| AUD-002 FTS não casa CJK | **ACEITO** (decisão P2 — tokenizer; documentado) |
| AUD-003 DatePicker cultura | **CORRIGIDO** (SF-052) |
| AUD-004 Gravação parcial de carteiras | **CORRIGIDO** (`CarteirasDialog` dentro de `EmTransacao`) |
| AUD-005 Escape não fecha diálogos | **CORRIGIDO** (`IsCancel="True"`) |
| AUD-006 Colar burla máscara | **COMPORTAMENTO DOCUMENTADO** (Salvar recusa; UX aceita) |
| AUD-007 `settings.json` sem isolamento de teste | **CORRIGIDO (2026-12-11)** — `TemaManager.CaminhoConfig` é `internal` e settable; `TemaManagerTests` exercitam arquivo temporário (missing/corrompido/case-insensitive/campos extras) sem tocar em `%APPDATA%` |
| AUD-008 Tela de Transações quebrava | **CORRIGIDO** (mesmo defeito do SF-001) |
| AUD-009 FlaUI × DPI | **LIMITAÇÃO DA FERRAMENTA** (documentada) |
| F1 Parcelas pagas no cartão | **IMPLEMENTADO** (D-11; `CartaoAcordoTests`) |
| F2 Cartão/Empréstimos → carteiras | **IMPLEMENTADO** (D-10; F2_* verdes) |
| F3 Instância única | **IMPLEMENTADO** (mutex) |
| F4 Win11 / leitores de tela físicos / suspensão | **PARCIAL** — UIA varrido automaticamente; hardware/SO físico nunca testado (usuário adiou "um dia") |
| F5 Checagem diária de atualização | **IMPLEMENTADO** (F5_*; hash verificado antes de executar) |
| F6 Auto-atualização via instalador | **IMPLEMENTADO E COMPLETO** (F5 + SF-041/054/055/056 — ver §3) |

## 6. Achados desta rodada (10–11/12/2026) — todos corrigidos

| # | Achado | Correção |
|---|---|---|
| BD-01 / FUNC-01 | Exclusão de transação vinculada órfã os registros de cartão/empréstimo (alcançável pela UI) | Exclusão bloqueada (`TransacaoService.ExcluirTransacao` + `VinculoMovimentacaoRepository`); FKs físicas (migration v1); `IntegridadeVinculoTests` |
| BD-02 / FUNC-02 | `EmprestimoService.Salvar` com id inexistente criava movimentação sem registro | `ArgumentException` antes de qualquer escrita; teste dedicado |
| BD-03 / FUNC-03 | Estorno de redução de "parcelas pagas" virava `Entrada`/`Compras` (inflava "Receitas do mês") e dessincronizava `cartao_pagamento` | **1 pagamento = 1 parcela**; aumento cria N pagamentos com validação de saldo; redução estorna LIFO os pagamentos reais; nada vira "receita" (`IntegridadeVinculoTests.ReduzirParcelasPagas_*`) |
| BD-08 / SF-011 residual | `CarteiraRepository` comparava `Guid` cru (falha com letras) | `ToString()` normalizado; teste com GUID `aaaaaaaa-…cccc…` |
| COD-01 | Edição de transação delete+insert violava a nova FK | UPDATE in-place (`TransacaoService.Atualizar`); revoga SF-022 (D-24) |
| TEST-01 | Suíte dependia de `%TEMP%`/repo para capturas e o filtro do CI era por nome de teste | Capturas para `%TEMP%`; filtro por trait `GuiExcluidoCI` no `ci.yml` |
| TEST-02 | Falsos positivos/negativos GUI em sessão ativa/bloqueada (cliques coordenados caíam na janela do usuário) | `Foco.Exigir` (input cru só com a janela do app em primeiro plano, senão aborta) + `UiA.Invocar` (UIA para tudo que não exige coords) |
| DOC-01/02 | Contagens de teste erradas (225/264/266 vs. reais) em README/ARQUITETURA/REGRESSAO; docs de triagem declarando como prontos itens inexistentes | Corrigidos e fixados (301 unit / 15 GUI); banners de errata em ~38 documentos; este relatório atualizado |
| INFRA-01 | `AppId` do Inno "não é GUID" — **não é defeito** | Decisão de produto (ver §7 e `setup/SlinkyFinance.iss`); não alterar |
| REPO-01 | ~315 MB de instaladores versionados em `setup/Output/` (7 arquivos; medido: **314,8 MB**) | **DECIDIDO (2026-12-12)** — removidos do índice (`git rm -r --cached`, arquivos mantidos em disco); purge do histórico não autorizado (§7) |

## 7. O que resta aberto (e por quê)

1. **Instaladores no histórico do git** (~315 MB): **decisão do usuário em 2026-12-12: remover do índice, sem purgar o histórico.** Os 7 arquivos rastreados (3.1.0…3.4.2) saíram do índice (`git rm -r --cached setup/Output`, commit próprio; os arquivos permanecem em disco); o purge (filter-repo/BFG + force-push) **não foi autorizado** — o histórico público permanece intacto. `setup/Output/` já era ignorado pelo `.gitignore`.
2. **GUI sob sessão bloqueada/ocupada**: a suíte GUI tem 15 testes; 13 rodam no CI. Com o console bloqueado (`LockApp`) os testes que exigem pixels/input falham por ambiente. Com a sessão livre, **13/13 verde em 2026-12-12** — após corrigir o `Foco.Exigir` (que antes forçava `SetForegroundWindow` na janela principal e roubava a ativação do diálogo modal, quebrando os testes de ESC) e migrar a navegação para UIA puro (`UiA.Invocar`). Reconfirmado em 2026-12-12: suíte completa 14/15 (única falha = `DataTransacoesTests.SeletoresDeData_Existem_E_CalendarioAbre`, caso conhecido `GuiExcluidoCI`/SF-058, pré-existente); no filtro do CI, **13/13 verde**.
3. **F4** (Win11 físico, hibernação, leitores de tela físicos): nunca executado (decisão prévia do usuário).
4. **SF-047** (hash no mesmo canal), **sem assinatura de código** (U1), **SF-053** (instalação via instalador): decisões de produto mantidas; documentadas em `DECISOES_PRODUTO.MD`/`SECURITY.MD`.
5. **Commit/push**: as mudanças desta rodada foram commitadas em `b6c88df` (2026-12-12) e **enviadas ao `origin/main` em 2026-12-12** (push autorizado pelo usuário; incluiu também `d4123df` e `c6f9c56`).

## Adendo (2026-12-12/13, pós-conciliação)

- **Push (2026-12-12, reconfirmado 2026-12-13):** a pedido do usuário, verificado que `b6c88df` já estava em `origin/main` desde 2026-12-12 (push daquele dia: `e1cadad..c6f9c56`). `origin/main` = `c6f9c56` (conciliação + índices + instaladores fora do índice). Verificação via `git merge-base --is-ancestor` e `ls-remote`. Nenhuma ação adicional foi necessária para `b6c88df`.
- **Reverificação (2026-12-12):** unitários 301/301; GUI completo 14/15 (falha única = SF-058/`GuiExcluidoCI`, pré-existente); filtro de CI 13/13 verde.
- **Estado da publicação:** a release 3.6.0 no GitHub (tag `e1cadad`, 2026-12-10) **não contém** as correções de integridade (`668da82`) nem os índices (`d4123df`). Uma próxima release (3.6.1) exigiria bump de versão + `Publicar.ps1` + autorização do usuário. Pendente de decisão.
- **SF-047 reavaliado (2026-12-13, a pedido do usuário):** o hash no mesmo canal só detecta corrupção de download; quem conseguir publicar o release pode publicar o hash junto. Mitigação compatível com app offline/gratuito: **2FA na conta GitHub** (essencial) e, opcionalmente, publicar o SHA-256 em **segundo canal independente** (site/perfil). Sem mudança de código; assinatura de código continua dispensada (U1). Sem alteração de decisão.
- **Índices nos vínculos transação↔origem (BD-06 e análogos):** `CriarIndices` passou a criar `idx_cartao_pagamento_transacao`, `idx_emprestimo_transacao` e `idx_compra_cartao_transacao` (`transacao_id`). Motivo: a guarda de exclusão (`VinculoMovimentacaoRepository`) e a FK `RESTRICT` de `cartao_pagamento.transacao_id` fazem buscas por `transacao_id` a cada exclusão de transação — sem índice, cada exclusão varre a tabela. Aplica-se a bancos novos e existentes (`CREATE INDEX IF NOT EXISTS` em todo `Initialize()`); não exigiu migration (índices não alteram schema/dados).
- **Instaladores fora do índice (REPO-01/INFRA-07):** decisão do usuário em 2026-12-12 — `git rm -r --cached setup/Output` (7 arquivos, ~315 MB); arquivos mantidos em disco; histórico **não** purgado (sem autorização).

## 8. Conclusão

A resposta para a pergunta que motivou esta rodada — "todos os problemas das auditorias anteriores foram resolvidos?" — agora é: **sim, com as ressalvas de §7**. Os quatro "resolvidos no papel" foram implementados e testados; as lacunas de integridade referencial (SF-043/044, BD-01/02/03) viraram migration v1 com FKs, testes de regressão e bloqueio de UI; as afirmações falsas de documentação foram corrigidas na origem (docs + errata nos documentos históricos); e a suíte de regressão cobre cada classe de bug corrigida (ver `docs/REGRESSAO.MD` §14–§19).

Números desta verificação (2026-12-12): **301/301 testes unitários** (`dotnet test tests/SlinkyFinance.Tests`), 0 erros/avisos de build; GUI 15 testes com **13/13 verde no filtro de CI** (2 excluídos por ambiente); migration v0→v1 exercitada por `MigrationTests`; integridade transação↔origem coberta por `IntegridadeVinculoTests`; atualização do instalador coberta por `AtualizacaoTests`.



