# Guardas de regressão — cada classe de bug e o teste que a prende

Este documento mapeia **cada classe de bug** que já chegou ao usuário (ou quase)
nas rodadas de auditoria (2026-11) ao **teste automatizado que a impede de
voltar**, com o modo de reprodução manual. Se um bug desta lista regressar, é
porque o teste correspondente foi removido, enfraquecido ou ignorado.

Executar as suítes:

```bash
dotnet test tests/SlinkyFinance.Tests           # 343 testes do Core (net10.0, ~35 s)
dotnet test tests/SlinkyFinance.Avalonia.Tests  # 11 testes headless da UI Avalonia (net10.0, ~1 s)
dotnet test tests/SlinkyFinance.GuiTests        # 22 casos GUI WPF (sessão interativa; 20 no CI)
```

Requisitos da suíte GUI WPF: Windows com sessão interativa (o runner do CI atende),
`.NET 10`; o aplicativo é lançado com banco isolado em `%TEMP%` (`SLINKYFINANCE_DB_PATH`),
exceto `DataTransacoesTests` (ver limitação WAL abaixo). Os testes que injetam
entrada crua (mouse/teclas via SendInput: ESC de fechar diálogo, duplo clique na
lista, DataTransacoes) só rodam com a janela realmente em primeiro plano: o
helper `Foco.Exigir` aborta com erro claro em vez de clicar na janela de outro
programa (checagem pura — não força o foco, que quebraria a ativação do diálogo
modal). A navegação entre telas usa UIA (`UiA.Invocar`), que não depende de foco
nem de injeção. Testes que exigem input cru/pixels falham em sessão
bloqueada/sem foco — é limitação do ambiente, não regressão do app.

Distribuição da suíte GUI (22 casos): `AcessibilidadeTests` 2, `AlinhamentoTests` 2,
`CapturaTests` 3, `CorrompidoTests` 1, `DataTransacoesTests` 1, `GuiTests` 6,
`TemaManagerTests` 7 (5 métodos; theory com 3 casos). Todos rodam no CI: os dois
casos que antes levavam `GuiExcluidoCI` foram corrigidos na auditoria de testes
(`DataTransacoesTests` passou a semear pela própria UI em vez de 2ª conexão WAL, e
`Navegacao_AlcancarTodasAsVisoes` usa UIA com espera de foco), então o filtro
`Category!=GuiExcluidoCI` foi removido do `ci.yml`.
Os testes de GUI WPF que dependem de input cru/pixels passam com desktop livre
(13/13 em 2026-12-12, após tornar a navegação UIA e o `Foco.Exigir` uma checagem
pura sem efeitos sobre o foco — ver D-28); numa sessão bloqueada/ocupada, falham
os que dependem de input cru ou de pixels. A suíte headless Avalonia não depende de
desktop e roda também no job Linux do CI.

---

## 1. Codificação de fontes (mojibake no binário)

- **Sintoma histórico**: MessageBox de instância única exibia "O Slinky Finance jÃ¡
  estÃ¡ em execuÃ§Ã£o."; strings de log garimpadas ("backup diÃ¡rio").
- **Causa raiz**: um **único byte cp1252 inválido** (0xE3) dentro de um comentário
  de `App.xaml.cs`. O Roslyn valida o arquivo como UTF-8, falha, e recodifica o
  **arquivo inteiro** no codepage ANSI — todas as strings acentuadas do arquivo
  viram mojibake no binário. Arquivos UTF-8 válido **sem BOM** compilam
  corretamente (o BOM é opcional; a validade estrita não é).
- **Guarda**: `ConsistenciaProjetoTests.Fontes_SaoUtf8Estrito` — varre **todos**
  os `.cs` e `.xaml` de `src/` decodificando com `UTF8Encoding(throwOnInvalidBytes: true)`;
  cada arquivo é um caso nomeado da theory.
- **Reprodução manual**: gravar qualquer byte inválido (ex.: `ç` em cp1252 = 0xE7
  após uma sequência quebrada) em um .cs e reconstruir — o texto acento do
  binário sai "Ã©"/"Ã§".
- **Detecção em produção**: mojibake em `%APPDATA%\SlinkyFinance\erro.log` ou em
  qualquer diálogo = arquivo corrompido na árvore.

## 2. Bump de versão corrompendo o manifest (exe que não inicia)

- **Sintoma histórico**: release 3.4.5 com instalador cujo exe morria no arranque
  com "side-by-side configuration is incorrect"; CI 100% vermelho nos testes GUI.
- **Causa raiz**: o bump de versão do `Publicar.ps1` usava `-replace` (que troca
  **todas** as ocorrências) de `version="[0-9.]+\.0"` no `app.manifest` — atingiu a
  declaração XML (`<?xml version="1.0"?>`) e o `manifestVersion="1.0"` além do
  `assemblyIdentity`, gerando um manifest inválido.
- **Guardas**:
  - `ConsistenciaProjetoTests.Manifest_TemEstruturaValidaEVersaoSincronizada` —
    valida o manifest como XML: declaração `1.0` intacta, `manifestVersion="1.0"`,
    e `assemblyIdentity/@version` **igual à `<Version>` do csproj + ".0"**;
  - `ConsistenciaProjetoTests.Versao_DoCsproj_CasaComOInstalador` — csproj ×
    `SlinkyFinance.iss` (o `-replace` de bump também é global no iss).
- **Reprodução manual**: aplicar o replace antigo no manifest, reconstruir e
  iniciar o exe — erro SxS imediato. O regex correto (em `Publicar.ps1`) só toca
  `(<assemblyIdentity[^>]*version=")[0-9.]+(")`.

## 3. Parsing monetário (D-03/D-16)

- **Sintoma histórico**: valores ≥ 1000 com vírgula decimal e sem milhar
  ("1234,56", "2500,0") eram **recusados** com "Valor inválido"; entradas de 28
  dígitos vazavam `OverflowException` (não-`ArgumentException`) por cima do
  guard de `long`.
- **Guarda**: `ValorMonetarioTests` — casos válidos incluem `1234,56`, `2500,0`,
  `123456,78`, `1.005`, `1.234.567`; recusados incluem os ambíguos (`1,005`,
  `10,123`, `0.500`, `1,234.56`) e os de estouro (`99999999999999999999`,
  `9999999999999999999999999999,99` — este último quebrava antes do guard).
- **Reprodução manual**: digitar `2500,00` em qualquer campo de valor e salvar —
  na 3.4.4 aparecia "Valor inválido".

## 4. Competência das movimentações de cartão/empréstimo (D-13)

- **Sintoma histórico**: editar uma compra/empréstimo re-datava a movimentação
  vinculada para **hoje**, movendo o lançamento de mês no dashboard ("Pedi
  emprestado com pagamento futuro inflando receita do mês atual"). Relatórios
  de auditoria afirmavam "RESOLVIDO com teste novo" — falso (nenhum teste
  existia); os relatórios receberam correção datada.
- **Guarda**: `RecursosNovosTests.F2_EditarCompra_PreservaDataDaMovimentacao` e
  `F2_EditarEmprestimo_PreservaDataDaMovimentacao` — re-datam a movimentação
  para `Hoje-30` via `Transacoes.Atualizar`, editam a origem e afirmam que a
  data não saltou.
- **Reprodução manual**: cadastrar compra, editar a movimentação para uma data
  antiga, editar a compra — na 3.4.6 a movimentação saltava para hoje.

## 5. Estorno de cartão/empréstimo (criação de dinheiro)

- **Sintoma histórico**: `EstornarMovimentacao` fazia DELETE direto no
  repositório. Se a movimentação vinculada tivesse sido reclassificada para
  "Aplicar em meta" (o TransacaoDialog permite), excluir a compra apagava a
  transação **sem reverter** `meta.AtualCentavos` — carteira de volta + meta
  mantida = patrimônio criado do nada (viola I1).
- **Guardas**: `F2_EstornoReverteMeta_QuandoMovimentacaoFoiReclassificada`
  (meta volta a zero, carteira volta ao inicial) e
  `F2_EstornoBloqueado_QuandoMetaParcialmenteResgatada` (SF-006: bloqueia com
  ArgumentException e o estado permanece íntegro).
- **Reprodução manual**: compra → editar a movimentação para "Aplicar em meta"
  → excluir a compra no Cartão — na 3.4.6 o acumulado da meta sobrava órfão.

## 6. Cores de texto dentro de templates (SF-025 estendido)

- **Sintoma histórico**: o estilo implícito de `TextBlock` (`Foreground` fixado)
  **vence** qualquer `Foreground` herdado/anexado dentro de templates — texto do
  botão primário saía azul-marinho sobre azul (2,89:1 no claro), "Excluir" nunca
  ficava vermelho, texto do toggle selecionado nunca ficava verde, estados
  IsToday/IsSelected/IsInactive do calendário ignorados; e a primeira tentativa
  de correção via `TemplateBinding Foreground` deixou o toggle **preto** (o
  TemplateBinding não resolve a cadeia `Binding(Tag) → DynamicResource`).
- **Guardas**:
  - `CapturaTests.VerificarCoresToggles` — o texto do toggle SELECIONADO
    ("Entrada") contém pixels na cor do estado (verde) e o NÃO selecionado não
    herda cor alheia, nos dois temas;
  - `CapturaTests.VerificarCoresBotoesEdicao` — "Excluir" vermelho e
    "Salvar/Atualizar" branco sobre o accent;
  - `CapturaTests.VerificarCoresDoCalendario` — célula de hoje na cor accent-
    soft, texto azul-acento, cartão do popup na cor do card.
- **Mecanismo (documentação viva)**: estilos implícitos de elementos **não-Controle**
  (TextBlock) atravessam fronteiras de template; para vencê-los o elemento dentro
  do template precisa de valor **local** (`TemplateBinding`/`Binding` explícitos no
  TextBlock) — `TextElement.Foreground` no ContentPresenter é apenas HERANÇA e
  perde. Cadeias de duas indireções (`Foreground=Binding(Tag)` →
  `Tag=DynamicResource`) também falham — por isso as variantes
  `BotaoAlternarVerde/Vermelho/Laranja` usam `DynamicResource` **direto** no
  trigger do estilo do botão.
- **Reprodução manual**: tema escuro → "Nova transação" → o toggle "Entrada"
  selecionado exibia texto preto na 3.4.6; "Excluir" no diálogo de edição nunca
  ficava vermelho antes da 3.4.6.

## 7. Alturas e alinhamento de campos (TextBox com padding duplo)

- **Sintoma histórico**: o campo Buscar (e todos os TextBox) com ~48px de altura
  contra ~30px dos ComboBox/SeletorData na mesma linha — o template aplicava o
  `Padding` como `Margin` no `PART_ContentHost`, mas o `TextBoxView` interno
  **já aplica** o `Padding` do controle.
- **Guarda**: `AlinhamentoTests.CamposDoFiltro_MesmaAlturaEAlinhamento` (retângulos
  UIA, tolerância ±2px) e `BotoesDoDialogoEdicao_NaMesmaLinha` (Excluir na mesma
  linha dos demais — o botão chegou a renderizar sem borda, fora da linha).
- **Reprodução manual**: comparar visualmente o campo Buscar com o campo Tipo na
  tela de transações (na 3.4.4 a diferença era óbvia).

## 8. Calendário do SeletorData (tema escuro ilegível / visões)

- **Sintoma histórico**: template padrão do WPF com texto preto sobre fundo
  transparente (ilegível no escuro); resquício do template padrão desenhando o
  dia de hoje; visão de meses/anos não alternava (o trigger errado —
  `DisplayMode` é do `Calendar`, não do `CalendarItem`).
- **Guardas**: `CapturaTests.CapturarCalendarioNosDoisTemas` — captura mês e
  meses nos dois temas + asserta cores por pixel (cartão, hoje, campo de data);
  `DataTransacoesTests` afirma que o popup abre (`AguardarCalendario`, padrão
  `WhileNull` — o helper antigo com `WhileTrue` invertido era código morto).
- **Convenções vivas** (docs/ARQUITETURA.MD > UI e temas): day/month buttons entram
  por `CalendarDayButtonStyle`/`CalendarButtonStyle` (estilos implícitos não
  atravessam a árvore do template do `CalendarItem`); troca de visão por
  `DataTrigger` no `DisplayMode` do `Calendar` ancestral.

## 9. SF-009 — banco corrompido

- **Sintoma histórico**: o teste validava o **diálogo errado** — o app da fixture
  segurava o mutex de instância única, então o segundo processo mostrava "já
  está em execução" antes do bootstrap e o teste passava vazio (e a captura
  arquivada mostrava o diálogo errado, com mojibake).
- **Guarda**: `CorrompidoTests.SF009_BancoCorrompido_MostraErroEEncerra` — classe
  PRÓPRIA sem app prévio, **asserta o texto** ("Falha ao iniciar"), fotografa e
  verifica o encerramento.
- **Reprodução manual**: gravar bytes aleatórios em um .db e apontar
  `SLINKYFINANCE_DB_PATH` para ele — mensagem clara + encerramento limpo.

## 10. Auto-atualização (F5/F6)

- **Sintoma histórico**: instalador podia ser executado sem verificação quando
  a release não publicava hash nas notas; teste F5 mutava o
  `%APPDATA%\SlinkyFinance\atualizacao.json` real do usuário.
- **Guardas**: `MainWindow.OferecerAtualizacao` recusa instalação silenciosa sem
  hash (abre a página da release) — [INCONFIRMADO em teste automatizado: requer
  rede/Release; coberto indiretamente por `ExtrairHashSetup`/`VerificarIntegridade`
  (unitários) e pela verificação ponta a ponta do `Publicar.ps1`];
  `F5_DeveVerificarHoje_MarcaUmaVezPorDia` roda com arquivo de controle em temp
  (restaura o original em `finally`).
- **Publicar.ps1 valida que o exe INICIA** (implementado após o incidente da
  3.4.5): após o publish, o fluxo de release lança o `dist\SlinkyFinance.exe`
  com banco temporário — falha de SxS/manifest aborta a release **antes** de
  empacotar um executável morto. Ressalva: se o app do usuário estiver rodando,
  a instância de validação mostra a caixa de instância única e encerra com
  código 1 — tratado como sucesso (o que importa é o processo ter se criado).
- **Pilha de segurança**: HTTPS + repositório fixo + SHA-256 publicado nas notas
  (formato parseado por `ExtrairHashSetup`) + recusa sem hash.

## 11. Cartão: entrada × parcelas e validação de saldo (D-17, revisão da D-10/D-15)

- **Sintoma histórico**: cadastrar um acordo parcelado com entrada (caso real:
  Nubank, 16× de R$ 86,65 + entrada paga) lançava a saída do **valor total** no
  cadastro e deixava a carteira **negativa** — o saldo real do usuário não cobre
  o financiamento inteiro, e por isso ele parcelou.
- **Causa raiz**: o modelo D-10 lançava o total no ato do cadastro (modelo de
  comprometimento), com exceção documentada à não-negatividade (D-15).
- **Novo modelo (D-14/D-17, registros novos)**: cadastro lança só a **entrada**;
  o financiado fica em "Total em aberto" e sai quando cada parcela é paga
  ("Pagar próxima parcela" — que cobre amortização com desconto da última — ou
  edição de "Parcelas já pagas"). Todo pagamento valida saldo (D-04 integral) e
  fica vinculado em `cartao_pagamento`. A última parcela absorve o resíduo de
  arredondamento ("Total em aberto" fecha exato com o financiamento).
- **Legados preservados**: registros com `transacao_id` do total (D-10) mantêm
  edição-reajuste (D-13), estorno com proteção de meta (SF-006) e não geram
  movimento por parcela; "Pagar próxima parcela" é bloqueado com orientação.
- **Guardas**: `CartaoAcordoTests` (16 testes) — saída só da entrada no cadastro;
  recusa e rollback sem saldo; pagamento de parcela valida saldo e incrementa
  `parcelas_pagas`; amortização com desconto não cria dinheiro fantasma; ciclo
  completo (cadastro → 2 pagamentos → exclusão) conserva o centavo; legados
  (edição sem movimento de parcela, exclusão estorna o total, pagamento
  bloqueado). `RecursosNovosTests.F1/F2_*` atualizados para o modelo novo; as
  guardas de legado usam inserção direta no repositório (formato pré-3.x).
- **Reprodução manual**: versão anterior → "Nova compra" com total 1.386,56 e
  saldo de 500 → saldo ficava −886,56. Agora: com entrada 75,33, sai só a
  entrada; cada parcela paga debita 81,95 (validando saldo).

## 12. Effect em contêiner → texto embaçado (ClearType desligado)

- **Sintoma**: o texto de toda a UI (soprattutto no tema escuro) aparecia
  borrado/embaçado — "borrão" visível nas capturas e relatado pelo usuário.
- **Causa raiz**: `DropShadowEffect` em contêineres que contêm texto (estilo
  `Card` em Global.xaml, popup do SeletorData, template de combo). No WPF, um
  `Effect` desliga o ClearType para o subtree inteiro (rasterização), e o
  texto passa a ser renderizado com suavização grayscale — o aspecto de
  "borrão". Não é defeito de fonte nem de tema.
- **Correção**: removidos todos os `DropShadowEffect`; a separação de cartões
  e popups sobre o fundo passa a vir de fundo + borda (BrushCard +
  BrushCardBorder). Removidos também os recursos `ColorShadow`/`ShadowOpacity`
  das duas paletas. Por consequência, os textos do tema escuro foram
  clareados (#E9EDF6 → #F4F6FB; #97A1B8 → #A9B3C9) para compensar a perda de
  peso visual da sombra e reforçar o contraste.
- **Guardas**: `ConsistenciaProjetoTests.XamlSemEffectEmConteiner` — nenhum
  .xaml em `src/` pode conter `Effect`/`DropShadowEffect`/`BlurEffect`
  (comentários são ignorados na checagem). `ContrasteTests` continua
  garantindo os pares texto/fundo ≥ 4,5:1 com as cores novas.
  `CapturaTests` foi ajustado para a nova cor de texto secundário no escuro e
  todas as capturas foram regeneradas (09/12/2026).
- **Reprodução manual**: versão anterior → abrir qualquer tela no tema escuro
  e observar o texto (efeito mais visível em fontes pequenas); com a correção,
  o texto renderiza nítido.

## 13. Literais de design espalhados (agora proibidos)

- **Sintoma**: raios (10/7/14/6/4/8) e tamanhos de fonte (11–34) copiados
  literalmente por dezenas de pontos no XAML; nenhuma fonte única para "raio
  de cartão" ou "fonte de título". Qualquer restyle exigia caça-literal e os
  diálogos "esquecidos" divergiam primeiro.
- **Causa raiz**: tokens de design inexistiam — só as cores tinham paleta.
- **Correção (D-21, restyle do modo escuro)**: tokens em `Global.xaml`:
  `RaioCard`=8, `RaioControle`=6, `RaioItem`=6, `RaioMinimo`=3;
  `FonteLegenda`=11 … `FonteHero`=34; `FontePrincipal` =
  "Segoe UI Variable Display, Segoe UI" (única ocorrência da pilha de fontes).
  Tema claro inalterado em cor; tema escuro adotou a paleta grafite do
  redesign (#111214/#16171A/#1B1C20, accent #3B6FD4). `BotaoPerigo` não usa
  mais `#FFFFFF` fixo (`BrushBranco`). Elevação continua por degraus de cor —
  a sombra (`ShadowOpacity`/`ColorShadow` do anexo do redesign) não foi
  reintroduzida (D-20).
- **Guardas**: `ConsistenciaProjetoTests.XamlSemLiteraisDeDesign` — qualquer
  `CornerRadius="N"`, `FontSize="N"` ou `FontFamily` fora de `FontePrincipal`
  em `src/**/*.xaml` reprova a suíte. `CapturaTests` continua fixando as
  cores-âncora do escuro (Card/Campo/Toggle/Hoje/Excluir) com os valores da
  nova paleta.
- **Reprodução manual**: qualquer `.xaml` com raio ou fonte literal falha no
  teste acima com a lista de ofensores.

---

## 14. Exclusão de movimentação vinculada (FUNC-01 / SF-044)

- **Sintoma**: na tela de Transações, excluir a movimentação de uma compra de
  cartão, empréstimo ou pagamento de parcela deixava o registro de origem órfão
  (compra fantasma, pagamento contando parcela que não existia mais) — e podia
  criar/destruir dinheiro no saldo.
- **Causa raiz**: inexistência de verificação de vínculo entre `transacao` e as
  tabelas de origem; o delete era cego.
- **Guardas**: `TransacaoService.ExcluirTransacao` recusa a exclusão
  (`ArgumentException`) quando a movimentação pertence a compra/empréstimo/
  pagamento (via `VinculoMovimentacaoRepository`); a exclusão legítima acontece
  só pelos fluxos de origem (`ExcluirTransacaoVinculada`, usado por Cartão e
  Empréstimos), que estornam corretamente. `IntegridadeVinculoTests` cobre:
  pagamento de parcela bloqueado, entrada de compra bloqueada, empréstimo
  bloqueado, vínculo legado bloqueado, exclusão comum permitida, estorno pelo
  fluxo da compra íntegro.
- **Reprodução manual**: cadastrar compra parcelada, pagar a 1ª parcela, excluir
  o lançamento do pagamento na tela de Transações — antes: órfão + divergência;
  agora: recusado com mensagem clara.

## 15. Edição de empréstimo inexistente criava movimentação fantasma

- **Sintoma**: `EmprestimoService.Salvar` com id inexistente criava a
  movimentação e não o empréstimo (dinheiro do nada).
- **Guardas**: `EmprestimoService.Salvar` lança `ArgumentException` antes de
  criar qualquer movimentação; `IntegridadeVinculoTests.SalvarEmprestimo_ComIdInexistente_FalhaSemCriarMovimentacao`.

## 16. Estorno de parcelas pagas virava "receita do mês" (FUNC-03 / BD-03)

- **Sintoma**: reduzir "parcelas já pagas" na edição da compra criava uma
  **Entrada** categorizada como `Compras` — inflando "Receitas do mês" no
  dashboard — e deixava `cartao_pagamento` inconsistente com o contador.
- **Causa raiz**: o estorno de parcela não tinha vínculo com o pagamento real;
  virava lançamento avulso de crédito.
- **Correção**: invariante "1 pagamento = 1 parcela". Aumentar o contador cria
  um `cartao_pagamento` **por parcela** (com a movimentação correspondente, com
  validação de saldo); reduzir estorna em LIFO os pagamentos reais (cancela o
  pagamento e estorna a movimentação pelo caminho vinculado); nada entra em
  "Receitas do mês". Desconto da última parcela (amortização) mantido.
- **Guardas**: `IntegridadeVinculoTests.ReduzirParcelasPagas_EstornaPagamentosERestauraSaldo_NaoContaComoReceita`,
  `ReduzirParcelasPagas_SemPagamentosReais_SoAjustaContador`,
  `AumentarParcelasPagas_CriaUmaMovimentacaoPorParcela`, e
  `CartaoAcordoTests` (modelo novo completo).

## 17. Integridade referencial física (FKs + migration v0→v1)

- **Sintoma**: nenhuma FK entre `compra_cartao_credito`/`emprestimo`/
  `cartao_pagamento` e `transacao`; órfãos possíveis por qualquer caminho
  (inclusive legado); nenhuma versão de schema para evoluir o banco do usuário.
- **Correção**: `Database` aplica migração versionada (`PRAGMA user_version`):
  bancos v0 (ou sem versão) passam por backup pré-migração, reconstrução das
  tabelas com FKs (`transacao_id` SET NULL para vínculos opcionais, RESTRICT
  para pagamento→transação), reparo de órfãos **antes** de criar as FKs,
  validação `foreign_key_check` dentro da transação (rollback se falhar) e só
  então `user_version=1`. Bancos novos já nascem com FKs.
- **Efeito colateral aceito**: a atualização de movimentação passou a ser
  in-place (UPDATE) em vez de delete+insert — o estado anterior quebrava o
  `SET NULL` em cascata. Ver D-23/D-24 em `docs/DECISOES_PRODUTO.MD`
  (revoga o "manter delete+insert" do SF-022).
- **Guardas**: `MigrationTests` (migração a partir de v0 realista — commit
  intermediário com órfãos — backup criado, FKs presentes no sqlite_master,
  órfãos reparados, rollback forçado), `IntegridadeVinculoTests` (exclusão
  vinculada impossível pelas vias de UI).

## 18. GUID cru em comparação de carteira (SF-011 residual / BD-08)

- **Sintoma**: `CarteiraRepository` comparava `Id` cru com `Guid.ToString()` em
  partes; GUIDs com letras minúsculas/maiúsculas divergiam por casing e a soma
  de transferências saía errada.
- **Guarda**: `IntegridadeVinculoTests.Transferencias_ComGuidComLetras_SaoSomadasCorretamente`.

## 19. Atualização automática: app fechava antes do instalador (SF-041/054/055)

- **Sintoma**: ao aceitar a atualização, o app fechava imediatamente; se o
  instalador falhasse (UAC recusado, arquivo ausente, antivírus), o usuário
  ficava sem app e sem update. Janela de download não tinha Owner nem cancelar.
- **Correção**: `MainWindow` abre a janela de download como filha (Owner) com
  botão **Cancelar** ligado a `CancellationTokenSource`; `AtualizacaoService.AguardarPartidaInstaladorAsync`
  monitora o processo do instalador por uma janela de tempo (exit 0 →
  `Concluido`; exit ≠ 0 → `Falha`, app **não fecha**; ainda vivo →
  `EmExecucao`, o Inno `CloseApplications`/`[Run]` fecha/reabre o app);
  `LimparInstaladoresAntigos` remove `SlinkyFinance-Setup-*.exe` antigos antes
  de baixar; `CapturaTests`/`CorrompidoTests` gravam capturas em `%TEMP%`
  (override `SLINKYFINANCE_CAPTURAS_DIR`) em vez de sujar o repositório.
- **Guardas**: `AtualizacaoTests` — falha/sucesso/em execução/cancelamento do
  `AguardarPartidaInstaladorAsync`, limpeza da pasta de staging,
  `VerificarIntegridade` (SHA-256), `ExtrairHashSetup`, marcação diária.

## 20. Checagem de atualização comparava com a versão da biblioteca Core (1.0.0.0)

- **Sintoma**: o app na versão atual oferecia atualizar para a própria release
  ("atual: 1.0.0"); no CI, com `atualizacao.json` ausente no runner limpo, o
  diálogo modal de atualização desabilitava a janela principal e a navegação
  UIA falhava com `ElementNotEnabledException` (`0x80040200`).
- **Causa raiz**: `AtualizacaoService.VersaoAtual` lia o assembly de
  `SlinkyFinance.Core` (sem `<Version>` no csproj, ficava em `1.0.0.0`) em vez
  do assembly do executável (que recebe a versão do app, ex.: `3.8.0.0`).
- **Guardas**: `AtualizacaoTests.VersaoAtual_VemDoExecutavel_NaoDaBibliotecaCore`;
  a checagem diária é ignorada quando `SLINKYFINANCE_DB_PATH` está definido
  (execução isolada de teste/automação) nos dois frontends; `UiA.Invocar`
  aguarda o controle ficar habilitado e repete em `ELEMENTNOTENABLED`.
- **Reprodução manual**: apagar `%APPDATA%\SlinkyFinance\atualizacao.json` e
  abrir o app na versão mais recente — antes aparecia o diálogo de atualização
  apontando "atual: 1.0.0"; agora só há checagem (marca o arquivo) e nenhuma
  oferta de atualização quando a release é a mesma.

---

## Exclusões do CI

Nenhuma: a suíte GUI roda inteira no CI. O filtro `Category!=GuiExcluidoCI`
existiu para os 2 casos sensíveis ao ambiente (`Navegacao_AlcancarTodasAsVisoes` e
`DataTransacoesTests.SeletoresDeData_Existem_E_CalendarioAbre`, SF-058); ambos foram
corrigidos na auditoria de testes (seed pela própria UI; navegação UIA com espera de
foco) e o filtro foi removido do `ci.yml`. `CapturaTests` (3 testes) também roda no
CI: capturas + assertions de pixel, navegação via UIA com retry, processo
encerrado/aguardado entre testes e app de teste sem checagem de atualização (ver § 20).

## Como adicionar uma nova guarda

1. Identifique a **classe** do bug (não o sintoma isolado).
2. Prefira guarda no nível mais baixo possível que a pegue: unitário (regra),
   `ConsistenciaProjetoTests` (integridade de arquivos/config), GUI com UIA
   (estrutura visual) ou pixels (cor renderizada).
3. Registre a classe nesta página: sintoma → causa → teste → reprodução manual.
4. Um bug só é considerado fechado com o teste verde **no CI** e a reprodução
   manual documentada aqui.
