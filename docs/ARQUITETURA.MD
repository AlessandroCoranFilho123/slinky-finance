# Arquitetura do Slinky Finance

Este documento descreve a implementação real: o núcleo compartilhado em `src/SlinkyFinance.Core` (`net10.0`), a UI WPF de referência para Windows (`src/SlinkyFinance`, `net10.0-windows`) e a UI Avalonia multiplataforma (`src/SlinkyFinance.Avalonia`, `net10.0`). O registro histórico da migração está em [MIGRACAO_AVALONIA.MD](auditorias/MIGRACAO_AVALONIA.MD); as pendências ativas estão em [PENDENCIAS.MD](PENDENCIAS.MD).

## Visão geral

O aplicativo segue uma separação em camadas, sem frameworks de DI ou abstrações extras — o tamanho do projeto não justifica mais do que isso:

```
Views (WPF de referência)   Views (Avalonia)
          \                       /
   Services (regras de negócio) → Data (SQLite)
```

- **Core** (`src/SlinkyFinance.Core`) — Models, Data, Services, `Paleta`, `PlatformPaths`, `LogArquivo` e `ServicosFactory`, sem dependência de WPF/Win32.
- **Data** — `Database` mantém uma única conexão SQLite de longa duração (com pragmas de integridade aplicados na abertura) e realiza bootstrap/migrations do schema. Repositórios (`TransacaoRepository`, `CarteiraRepository`, `MetaRepository`, `CartaoCreditoRepository`, `EmprestimoRepository`) encapsulam SQL parametrizado e mapeamento para registros de domínio.
- **Services** — regras de negócio: validações de saldo, limites de meta, transferências, parcelas e exportação. Recebem repositórios por construtor.
- **Views** — a UI WPF mantém janela principal, views (`UserControl`) e diálogos (`Window`) com linhas pré-formatadas (`Views/Linhas.cs`) e templates XAML compartilhados (`Themes/Templates.xaml`). A UI Avalonia reproduz a mesma estrutura em `.axaml`, com views/diálogos injetando `Servicos` e `DialogoMensagem` próprio no lugar de `MessageBox`.

A composição acontece em `ServicosFactory.Criar(Database)`, usado pelos dois aplicativos; cada `App` resolve o caminho do banco e o ciclo de vida da conexão.

## Banco de dados

Arquivo no Windows: `%APPDATA%\SlinkyFinance\financas.db`; no Linux: `$XDG_DATA_HOME/SlinkyFinance/financas.db` (ou `~/.local/share/SlinkyFinance/financas.db`). Override para desenvolvimento via variável `SLINKYFINANCE_DB_PATH`.

O schema é mantido **compatível com a versão JavaFX 2.x** (mesmos nomes de tabelas, colunas, IDs de carteiras padrão e formato ISO `yyyy-MM-dd` para datas, centavos inteiros para valores), então bancos existentes funcionam sem migração manual. `Database.Initialize()`:

1. Cria tabelas se não existirem (`meta`, `carteira` com seed das duas carteiras padrão, `transacao`, `compra_cartao_credito`, `emprestimo`, `cartao_pagamento`, `transferencia_carteira`).
2. Aplica migrations incrementais (adiciona `comentario`, `categoria` e `carteira_id` em bancos antigos e preenche `carteira_id` nulo com a carteira Banco).
3. Cria índices das consultas frequentes.
4. Cria o índice textual FTS5 (`transacao_fts`) com tokenizer `unicode61 remove_diacritics 2` e triggers que mantêm o índice sincronizado em INSERT/UPDATE/DELETE.

### Versionamento de schema e integridade referencial (v1, 2026-12)

Desde a migration **v0 → v1** (`PRAGMA user_version`):

- **Chaves estrangeiras reais**: `compra_cartao_credito.transacao_id` e `emprestimo.transacao_id` → `transacao(id)` com `ON DELETE SET NULL`; `carteira_id` das mesmas tabelas → `carteira(id)` `SET NULL`; `cartao_pagamento.transacao_id` → `transacao(id)` `ON DELETE RESTRICT` e `cartao_pagamento.compra_id` → `compra_cartao_credito(id)` `CASCADE`; `transacao.meta_id`/`carteira_id` → respectivas tabelas com `SET NULL`; `transferencia_carteira.origem/destino` → `carteira(id)` `CASCADE`. Bancos novos já nascem com as FKs; bancos v0 são reconstruídos (rebuild das tabelas) preservando dados.
- **Migração segura**: backup do arquivo antes de migrar; órfãos (movimentação vinculada inexistente) são reparados **antes** de criar as FKs (`transacao_id = NULL` em compra/empréstimo; pagamentos órfãos de parcela são removidos e `parcelas_pagas` é decrementado); `PRAGMA foreign_key_check` valida tudo **antes do commit** (falha ⇒ rollback completo; o banco fica intacto); `user_version` só é marcado ao final.
- O mesmo caminho protege upgrades futuros: `DatabaseMigration` evolui `PRAGMA user_version` de forma monotônica.

### Transações SQL

Toda operação que combina mais de um comando (aplicar/resgatar meta, atualizar transação com reajuste de meta, exclusão com reversão) roda dentro de `Database.EmTransacao`, com reentrância para chamadas aninhadas. Garantias:

- Falha de validação no meio do caminho **não deixa estado parcial** (rollback completo).
- A atualização de uma transação é **in-place** (`UPDATE`): o saldo é conferido contra o saldo "sem a própria movimentação" (a linha é lida e o valor dela descontado antes da validação), e falha revertida pelo rollback. (A estratégia anterior delete+insert foi revogada porque o `DELETE` violava a FK `cartao_pagamento.transacao_id` `ON DELETE RESTRICT` e desfazia vínculos via `SET NULL` — ver D-24 em `docs/DECISOES_PRODUTO.MD`.)

## Regras de negócio principais

- Valores são sempre `long` em centavos; conversão texto↔centavos usa `ValorMonetario` (decimal exato, sem ponto flutuante), aceitando padrão pt-BR (`1.234,56`), vírgula decimal, ponto decimal e ponto de milhar (`1.005`).
- Saídas exigem saldo disponível **na carteira escolhida** (saldo inicial + transações + transferências recebidas − enviadas).
- "Aplicar em meta" é saída da carteira e entrada na meta, limitado ao restante do alvo; "Resgatar meta" é entrada na carteira, limitado ao acumulado da meta. Excluir/atualizar essas transações reverte o saldo da meta.
- Saldo inicial de carteira não pode ser negativo nem deixar a carteira com saldo negativo.
- O saldo total do dashboard é a soma dos saldos das carteiras.

## UI e temas

- Paletas WPF em `Themes/Palette.Light.xaml` e `Palette.Dark.xaml`; `TemaManager` troca o dicionário de recursos em tempo de execução e persiste a escolha em `settings.json` (padrão: seguir o sistema, via registro do Windows). A paleta escura foi renovada na rodada 12 (D-21): grafite neutro (#111214/#16171A/#1B1C20), accent #3B6FD4; a clara não mudou de cor (só ganhou a chave `BrushBranco`). Elevação continua por degraus de cor — nenhum `Effect` em contêiner (D-20).
- **Tokens de design (D-21)** em `Themes/Global.xaml`: raios `RaioCard`=8, `RaioControle`=6, `RaioItem`=6, `RaioMinimo`=3; fontes `FonteLegenda`=11 … `FonteHero`=34 (e `FonteTitulo`=20) e `FontePrincipal` = "Segoe UI Variable Display, Segoe UI" (única ocorrência da pilha de fontes). Nenhum `.xaml`/`.axaml` tem `CornerRadius`/`FontSize`/`FontFamily` literal — garantido por `ConsistenciaProjetoTests.XamlSemLiteraisDeDesign`. Os valores do tema claro acompanham automaticamente (tokens são compartilhados); só as cores são por paleta.
- `Themes/Global.xaml` concentra estilos (botões, campos, ComboBox, calendário, listas, barra de progresso, scrollbar fina); os componentes usam `DynamicResource`, então a troca de tema é instantânea.
- Barra de título acompanha o modo escuro do Windows via `DwmSetWindowAttribute` (`Views/JanelaNativa.cs`), com fallback silencioso (específico da UI WPF).
- **Avalonia** (`src/SlinkyFinance.Avalonia`): `AssemblyName` = `SlinkyFinance`; `OutputType` é `WinExe` no Windows e `Exe` nos demais sistemas (sem janela de console). `Paleta` no Core é a fonte única das cores; `App.MontarTemas()` monta as `ThemeDictionaries` Light/Dark a partir dela. Os tokens `Fonte*`/`Raio*` ficam em `App.axaml` com os mesmos nomes/valores do WPF e são consumidos por `DynamicResource`; `FluentTheme` é a base e `Themes/Styles.axaml` aplica os estilos. Diálogos usam `WindowDecorations="None"` com cartão arredondado e borda (`RaioCard`), sem barra de título do SO; a janela principal tem 1300×800 (mínima 960×600) e sidebar de 232 px. Datas usam controle próprio `SeletorData` com popup `CalendarioCompacto` (substitui o `DatePicker` do Avalonia, replicando o calendário WPF). A persistência usa o mesmo `settings.json` (`tema`: `claro`/`escuro`/`sistema`), no Windows em `%APPDATA%\SlinkyFinance` e no Linux em `$XDG_CONFIG_HOME/SlinkyFinance` (ou `~/.config/SlinkyFinance`). A detecção do sistema usa Registro no Windows e `gsettings` no Linux em melhor esforço (fallback claro). A UI não usa `MessageBox` (inexistente no Avalonia 12): confirmações/avisos passam por `DialogoMensagem`. Contraste WCAG é validado por `ContrasteTests` sobre a paleta do Core (14 pares de texto ≥ 4,5:1 e 2 pares gráficos ≥ 3:1) e por identidade com o XAML WPF.
- Ícones reaproveitam os PNGs da versão JavaFX (empacotados como recursos). Na UI WPF, os ícones de categoria/linha são **tingidos por tema** em runtime (`Icones.CorIconeCategoria()` → `BrushAccentTexto` do tema ativo, preservando o alpha — mesmo mecanismo de `CorIconeNav`, D-18): os PNGs roxos originais destoavam da paleta neutra. Na UI Avalonia o tint é feito com SkiaSharp (`SKColorFilter` no modo `SrcIn`), gerando um PNG tingido com alpha preservado e devolvendo um `Bitmap` comum em cache; em falha, devolve o ícone original sem tint. Coberto por `IconesTintTests`.

### Convenções e pegadinhas de template WPF (protegidas por teste)

- **Calendar** (`Views/SeletorData`): o template padrão do WPF usa texto preto sobre fundo transparente e fica ilegível no tema escuro. Os estilos do calendário vivem em `Global.xaml`. Dois detalhes que o template padrão exige:
  - Os botões de dia/mês (`CalendarDayButton`/`CalendarButton`) são criados em código **dentro da árvore do template do `CalendarItem`**, onde estilos implícitos de aplicativo não são aplicados — por isso entram pelas propriedades `Calendar.CalendarDayButtonStyle` e `Calendar.CalendarButtonStyle` (chaves `BotaoDiaCalendario`/`BotaoMesCalendario`).
  - A troca visão de dias ↔ visão de meses/anos é feita por **`DataTrigger` no `DisplayMode` do `Calendar` ancestral** (`RelativeSource FindAncestor`), pois `CalendarItem` não tem essa propriedade; o `CalendarItem` só popula as grades `PART_MonthView`/`PART_YearView` (nomes obrigatórios).
- **TextBox**: o `TextBoxView` interno já aplica o `Padding` do controle — o template NÃO deve repetir o padding como `Margin` no `PART_ContentHost`, senão o campo fica ~18px mais alto que ComboBox/SeletorData na mesma linha.
- **Cores de texto em botões (SF-025 estendido)**: o estilo implícito de `TextBlock` (que fixa `Foreground`) **vence** o `Foreground` herdado/anexado dentro de templates — corrigido nos templates de `BotaoPrimario`/`BotaoPerigo`/`BotaoAlternar`/`BotaoExcluir` e dos botões do calendário usando `TextBlock` explícito com `TemplateBinding` (valor local vence o estilo implícito). O estilo implícito e os templates de conteúdo elemento (`BotaoTema`, `BotaoData`) continuam com `ContentPresenter`. `BotaoExcluir` (base `BotaoSecundario` + texto vermelho) compartilha tamanho e linha com Cancelar/Salvar.
- Esses pontos têm regressão coberta por testes de GUI: `AlinhamentoTests` (alturas/alinhamento via retângulos UIA) e `CapturaTests` (cores do calendário amostradas por pixel nas capturas dos dois temas).

## Codificação de fontes (crítico para strings acentuadas)

- Todo `.cs` do projeto deve ser **UTF-8 estrito** (sem bytes inválidos). O compilador Roslyn valida o arquivo como UTF-8 e, **se houver um único byte inválido, recodifica o arquivo INTEIRO no codepage ANSI (cp1252)** — todas as strings acentuadas viram mojibake no binário (bug real da 3.4.x: a MessageBox de instância única exibia "jÃ¡ estÃ¡").
- Arquivos UTF-8 válido **sem BOM** compilam corretamente (verificado com repro mínimo no SDK em uso); BOM é opcional, consistência não é.
- Deteção: `python -c "open(arquivo, 'rb').read().decode('utf-8')"` em todos os `.cs`; o `erro.log` do app (`%APPDATA%\SlinkyFinance`) exibe as strings do runtime — mojibake lá = arquivo corrompido.

## Configuração do usuário (`settings.json`) — convenção (SF-050)

`%APPDATA%\SlinkyFinance\settings.json` (Windows) ou `$XDG_CONFIG_HOME/SlinkyFinance/settings.json` / `~/.config/SlinkyFinance/settings.json` (Linux) é **tolerante a campos desconhecidos e a campos ausentes**: propriedades novas são ignoradas por versões antigas e propriedades removidas não causam erro em versões novas (o parser nunca rejeita o arquivo; usa defaults). Não há `schemaVersion` próprio — o arquivo é pequeno demais para justificar um segundo esquema além das tolerâncias acima (decisão D-26 em DECISOES_PRODUTO). Quem escreve o settings é só o `TemaManager` (chave `tema`); leituras desconhecidas passam direto. As duas UIs compartilham o mesmo formato de arquivo; a persistência de tema do Avalonia é coberta pela suíte headless.

## Testes

`tests/SlinkyFinance.Tests` (`net10.0`, apenas Core) cobre com banco SQLite real em pasta temporária (`TestApp`):

- parsing e formatação monetária;
- validações e fluxos do `TransacaoService` (incluindo rollback de atualização, clamp de meta e reversão na exclusão);
- saldos e transferências de `CarteiraService`;
- bootstrap, migration de banco legado, FTS5 (prefixo, acento, purge automático) e filtro combinado;
- **integridade referencial e invariantes de vínculo** (`IntegridadeVinculoTests`): exclusão de movimentação vinculada recusada pela UI, estorno pelo fluxo de origem, estorno de parcelas (1 pagamento = 1 parcela, LIFO), GUIDs com letras em transferências;
- **migração v0→v1** (`MigrationTests`): schema novo nasce com FKs, cópia pré-migração, reparo de órfãos, `foreign_key_check` gateando o commit, `user_version`;
- **SQLite/FTS5 isolado** (`SqliteFtsIntegrationTests`): pragmas do banco temporário e sincronização FTS5 em INSERT/UPDATE/DELETE;
- **caminhos** (`PlatformPathsTests`): `%APPDATA%` no Windows, XDG absoluto/fallback e rejeição de XDG relativo no Linux;
- **atualização automática** (`AtualizacaoTests`): partida do instalador (falha/sucesso/em execução/cancelamento), limpeza de instaladores antigos, hash SHA-256, marcação diária; helpers de shell usam `cmd.exe` no Windows e `/bin/sh` no Linux;
- regras de cartão, empréstimos e metas;
- formatos dos exportadores CSV/TXT.

`tests/SlinkyFinance.Avalonia.Tests` (`net10.0`, `Avalonia.Headless 12.2.2`) valida a UI Avalonia sem janela real, com banco/configuração temporários (11 testes):

- tokens de design e `ThemeDictionaries` Light/Dark derivadas de `Paleta`;
- construção/atualização das 6 views com dados semeados e estado vazio;
- navegação do `MainWindow` e alternância de tema;
- construção dos diálogos; `DialogoMensagem` (botões e fechamento); `TransacaoDialog` e `MetaDialog` (validação e salvamento);
- `MascaraValor` e persistência/fallback de `TemaManager`;
- `IconesTintTests.TingirPng_AplicaCorAlvoEPreservaAlpha` — tint SkiaSharp aplica a cor alvo preservando o alpha.

`tests/SlinkyFinance.GuiTests` (`net10.0-windows`) exercita a interface WPF real via UIA/FlaUI (app com banco isolado em `%TEMP%`):

- `GuiTests` — navegação, criação de transação pela UI, diálogos, teclado, persistência;
- `DataTransacoesTests` — seletores de data da tela de transações (o filtro por datas é coberto em unitários; **excluído do CI**: semear o banco por segunda conexão SQLite não é visível para a conexão WAL já aberta pelo app — limitação de ambiente documentada em SF-058);
- `AlinhamentoTests` - alturas/alinhamento dos campos do filtro e da linha de botões do diálogo de edição;
- `CapturaTests` - captura todas as telas/diálogos e o calendário nos dois temas em `%TEMP%\slinkyfinance-capturas` (defina `SLINKYFINANCE_CAPTURAS_DIR` para gravar em `docs/imagens`) e **asserta cores por pixel** (cartão do popup, dia de hoje, campo de data) para prevenir regressão de contraste;
- `AcessibilidadeTests` - varredura de árvore UIA;
- `TemaManagerTests` - persistência/fallback do `TemaManager` WPF (movido para cá quando a suíte Core virou `net10.0`).

Contagens atuais (Release local Windows): **343 Core** (`SlinkyFinance.Tests`) + **11 headless Avalonia** (`SlinkyFinance.Avalonia.Tests`) + **22 casos GUI WPF** (20 no filtro `Category!=GuiExcluidoCI`; `Navegacao_AlcancarTodasAsVisoes` e `DataTransacoesTests` excluídos via trait `GuiExcluidoCI`). Os testes de GUI exigem sessão interativa do Windows (no CI rodam no runner windows-latest, exceto os sensíveis a ambiente — ver `ci.yml`). Testes que dependem de entrada crua do SO (clique/teclas via SendInput) ou de pixels renderizados **só passam com o app em primeiro plano e a sessão desbloqueada** — fora disso falham por ambiente, não por defeito do app (ver `docs/REGRESSAO.MD` § Requisitos da suíte GUI; o helper `Foco.Exigir` impede cliques na janela errada). A navegação entre telas usa UIA sem input cru (`UiA.Invocar`).

O mapa completo **classe de bug → teste que a prende → reprodução manual** está em [REGRESSAO.MD](REGRESSAO.MD) — toda classe de bug nova deve ser registrada lá com sua guarda.

## Publicação

### Variante Avalonia (Windows e Linux)

Comandos validados localmente (framework-dependent, `--self-contained false`):

```bash
dotnet publish src/SlinkyFinance.Avalonia -c Release -r win-x64 --self-contained false -o publish/win-x64
dotnet publish src/SlinkyFinance.Avalonia -c Release -r linux-x64 --self-contained false -o publish/linux-x64
```

- `publish/win-x64`: `SlinkyFinance.exe`, `SlinkyFinance.dll`, `SlinkyFinance.Core.dll`, runtimeconfig/deps, dependências Avalonia/Skia e `e_sqlite3.dll`.
- `publish/linux-x64`: host `SlinkyFinance`, `SlinkyFinance.dll`, `SlinkyFinance.Core.dll`, runtimeconfig/deps, dependências Avalonia/Skia e `libe_sqlite3.so`.
- O workflow `.github/workflows/ci.yml` tem jobs `windows` e `linux` que compilam, rodam as suítes portáveis (Core + headless Avalonia) e publicam/verificam os artefatos correspondentes. O job Linux ainda não foi executado no GitHub enquanto não houver push; empacotamento Linux (`.deb`/AppImage/Flatpak, `.desktop`, ícone) e atualização automática Linux permanecem pendentes (ver [PENDENCIAS.MD](PENDENCIAS.MD)).
- No Avalonia a verificação de atualização apenas avisa e abre a página de download; não há instalação automática como no WPF.

### Variante WPF (referência Windows)

`dotnet publish src/SlinkyFinance -c Release -o dist` produz um único `SlinkyFinance.exe` autocontido (`win-x64`, ReadyToRun, bibliotecas nativas embutidas — extraídas para `%TEMP%\.net` na primeira execução).

### Release completa (automatizada)

`powershell -File setup/Publicar.ps1 -Versao X.Y.Z` (a partir do worktree da `main`, árvore limpa) executa o fluxo inteiro:

1. bump da versão em `SlinkyFinance.csproj`, `app.manifest` e `setup/SlinkyFinance.iss` + commit;
2. build Release + testes do Core (`SlinkyFinance.Tests`);
3. publicação do exe (`dist/`) e geração do instalador com Inno Setup (`setup/Output/SlinkyFinance-Setup-<versão>.exe`);
4. push do `main`;
5. criação da release no GitHub (via API, usando a credencial do Git Credential Manager) com o instalador como asset e os hashes SHA-256 do exe e do instalador nas notas — é esse hash que o auto-atualizador confere (`AtualizacaoService.ExtrairHashSetup`);
6. verificação ponta a ponta: `releases/latest` apontando para a nova versão, hash parseável nas notas e SHA-256 do asset baixado igual ao publicado.

O aplicativo verifica atualização 1× por dia (`AtualizacaoService`): release publicada = atualização entregue automaticamente. Requisitos locais: .NET SDK, Inno Setup 6 e credencial GitHub do `git-credential-manager`.


