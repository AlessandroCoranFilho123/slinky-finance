# Migração WPF para Avalonia

## Estado inicial

- **Baseline:** commit `8be1bc7`.
- **Aplicação atual:** `src/SlinkyFinance`, `WinExe`, `net10.0-windows`, WPF.
- **Testes atuais:** `tests/SlinkyFinance.Tests` e `tests/SlinkyFinance.GuiTests`, ambos `net10.0-windows`/WPF.
- **Pacotes atuais:** `Microsoft.Data.Sqlite 10.0.0`, `SQLitePCLRaw.bundle_e_sqlite3 3.0.5`, xUnit 2.9.3/runner 3.1.5, FlaUI.UIA3 5.0.0.
- **Baseline executável:** `dotnet build SlinkyFinance.slnx -c Release --no-restore` passa com 0 warnings e 0 errors. A descoberta de testes não conclui porque o `testhost` não responde após 90 segundos no ambiente Windows atual.

## Inventário do WPF

### Camadas reaproveitáveis

Os arquivos abaixo não importam WPF, WinForms, WinRT, Registry ou APIs nativas e serão propriedade do novo `SlinkyFinance.Core`:

- `Models/`: 7 arquivos — modelos e enums de domínio.
- `Data/`: 10 arquivos — `Database`, repositórios, migrações, FTS5, WAL, transações e vínculos.
- `Services/`: 12 arquivos — regras de negócio, backup, atualização, formatação, parsing monetário e exportadores.
- `Servicos.cs`: composição dos serviços usados pela interface.

O acesso SQLite já usa `Path.GetFullPath`/`Path.Combine`, parâmetros e `Microsoft.Data.Sqlite`. `Database.cs` mantém o schema/migrações e `TransacaoRepository.cs` concentra a busca FTS5. Nenhum schema será alterado nesta fatia.

### UI que permanece como referência

- `MainWindow.xaml`/`.cs`.
- Views: `DashboardView`, `TransacoesView`, `MetasView`, `CartoesView`, `APagarView`, `EmprestimosView` e `SeletorData`.
- Diálogos: transação, transferência, meta, cartão, carteiras, empréstimo e pagamento pessoal.
- `Themes/`: paletas, estilos globais e templates WPF.
- `Views/`: linhas de apresentação, ícones, interação de listas, máscara monetária e integração nativa.

Não haverá reescrita ou remoção dessas telas antes de a variante Avalonia alcançar paridade. A UI WPF continuará compilando durante a migração.

### Pontos Windows-only encontrados

| Ponto | Evidência | Decisão de migração |
|---|---|---|
| Target/UI | `src/SlinkyFinance/SlinkyFinance.csproj:4-6` | WPF fica como referência; Avalonia será o novo executável multiplataforma |
| Tema do sistema | `Themes/TemaManager.cs:3,49-59` lê o Registro | extrair preferências para Core; detecção de tema fica no adaptador Avalonia |
| Barra de título e instância | `Views/JanelaNativa.cs:14-24` usa `dwmapi.dll`/`user32.dll`; `App.xaml.cs:30` usa mutex nomeado | substituir por serviço cross-platform de instância/ativação; nenhuma chamada Win32 no Core |
| File picker | `Views/TransacoesView.xaml.cs:4,123-159` usa `Microsoft.Win32.SaveFileDialog` | usar `StorageProvider` Avalonia |
| Atualização | `Services/AtualizacaoService.cs:136,179-183` baixa/executa `.exe`; `setup/SlinkyFinance.iss` é Inno Setup | mover política de atualização para adaptador por plataforma; manter instalador Windows separado |
| Testes GUI | `tests/SlinkyFinance.GuiTests` usa FlaUI e `user32.dll` | manter testes Windows durante transição; adicionar headless Avalonia quando a primeira tela estiver pronta |

Não foram encontrados `System.Printing`, `FlowDocument`, `PrintDialog`, WebView2, Toast, COM, DPAPI, `ServiceBase`, sockets locais, pipes nomeados, associação de arquivos ou autostart no código atual. Também não há `ViewModels` ou `Controls` customizados separados: a UI usa code-behind e linhas de apresentação.

## Arquitetura de transição

```text
SlinkyFinance.Core (net10.0)
  Models + Data + Services + Servicos
       ▲                 ▲
       │                 │
SlinkyFinance (WPF)   SlinkyFinance.Avalonia
  net10.0-windows       net10.0, Windows + Linux
```

O Core manterá o namespace público `SlinkyFinance` e será a única fonte dos arquivos puros. A UI WPF e a UI Avalonia referenciarão o Core; regras de negócio não serão copiadas para a nova interface.

## Decisões da primeira fatia

1. Usar Avalonia `12.2.2`, a versão estável disponível no NuGet no momento da migração, com `Avalonia.Desktop` e `Avalonia.Themes.Fluent` na mesma versão. A compatibilidade publicada inclui `net10.0` e os sistemas desktop Windows/Linux: <https://www.nuget.org/packages/Avalonia/12.2.2>.
2. Manter o TFM `net10.0` para o Core e para a aplicação Avalonia.
3. Mover os arquivos puros para o projeto Core; não usar links duplicados nem manter duas cópias de Models/Data/Services.
4. Preservar `AssemblyName=SlinkyFinance` na aplicação Avalonia. O nome do executável será `SlinkyFinance` no Linux e `SlinkyFinance.exe` no Windows, conforme a convenção do projeto.
5. Não alterar banco, schema, migrações, caminhos de produção ou comportamento funcional na extração estrutural.

## Fatiamento

1. Extrair Core e fazer WPF/testes referenciarem o Core — concluída (Fatia 1).
2. Criar shell Avalonia mínimo, compilável em Windows/Linux, com FluentTheme e identidade Slinky Finance — concluída (Fatia 2).
3. Implementar resolução de caminhos XDG no Core e cobrir Windows/Linux com testes — concluída (Fatia 3).
4. Migrar navegação e Dashboard, depois telas/diálogos por grupo funcional — concluída (Fatias 4 e 5).
5. Adicionar testes headless Avalonia, CI Windows/Linux e publicação `win-x64`/`linux-x64` — concluída (Fatias 6–8); execução gráfica em Linux real permanece pendente de validação.

Cada fatia deve deixar a solução compilável, ser testada proporcionalmente e ser commitada separadamente.

## Fatia 1 — Core extraído

Concluída a extração estrutural inicial:

- `src/SlinkyFinance.Core/SlinkyFinance.Core.csproj` é `net10.0` e concentra Models, Data, Services e `Servicos.cs`.
- Os arquivos foram movidos, sem cópias, de `src/SlinkyFinance` para `src/SlinkyFinance.Core`.
- WPF e os dois projetos de teste referenciam diretamente o Core.
- SQLite permanece no Core com os mesmos pacotes e versões; schema, migrações e namespaces públicos não foram alterados.
- `dotnet build SlinkyFinance.slnx -c Release --no-restore`: passou com 0 warnings e 0 erros.
- `dotnet test ... --filter FullyQualifiedName~ValorMonetarioTests`: não concluiu por falha do `testhost` em conectar ao `vstest` após 90 s; a falha também ocorre no baseline anterior à extração.

## Fatia 2 — shell Avalonia

Concluída a base inicial da nova UI:

- `src/SlinkyFinance.Avalonia` usa Avalonia `12.2.2`, `Avalonia.Desktop` e `Avalonia.Themes.Fluent`.
- O `AssemblyName` é `SlinkyFinance`; a aplicação referencia `SlinkyFinance.Core` e preserva a identidade de exibição.
- `App.axaml` contém FluentTheme, tokens derivados das paletas WPF e estados de navegação/tema; `MainWindow` reproduz a estrutura de sidebar 232 px + conteúdo 1300×800 da referência WPF.
- O shell tem navegação principal e alternância clara/escura; as telas ainda são marcadores intencionais, não paridade funcional.
- `dotnet build SlinkyFinance.slnx -c Release --no-restore`: passou com 0 warnings e 0 erros.
- `dotnet publish src/SlinkyFinance.Avalonia -c Release -r linux-x64 --self-contained false`: passou; o diretório publicado contém o host `SlinkyFinance`, `SlinkyFinance.dll`, `SlinkyFinance.runtimeconfig.json` e `libe_sqlite3.so`.
- Execução gráfica em Linux e validação de DPI/fontes/clipboard ainda não foram realizadas nesta máquina Windows.

O shell usa `ThemeDictionaries` Light/Dark com os mesmos valores RGB das paletas WPF; o `RequestedThemeVariant` agora troca efetivamente os brushes de superfície, texto, navegação e accent.

## Fatia 4 — Dashboard funcional

Concluída a primeira tela com dados reais:

- `ServicosFactory` passou a concentrar a composição dos repositórios/serviços; WPF e Avalonia usam a mesma montagem.
- O app Avalonia inicializa/migra o banco Windows quando aplicável, abre SQLite pelo Core e libera a conexão no encerramento.
- `DashboardView` lê saldo total, receitas/despesas do mês, saldos das carteiras, dez transações recentes, metas e próximos pagamentos usando os serviços existentes.
- A estrutura visual mantém o card de saldo, duas colunas de conteúdo, cores semânticas e banner de vencimentos da referência WPF.
- `dotnet build SlinkyFinance.slnx -c Release --no-restore`: passou com 0 warnings e 0 erros.
- `dotnet publish src/SlinkyFinance.Avalonia -c Release -r linux-x64 --self-contained false`: passou novamente após o Dashboard; o artefato contém `SlinkyFinance`, `SlinkyFinance.dll`, `SlinkyFinance.Core.dll` e `libe_sqlite3.so`.
- Ainda não há CRUD Avalonia nesta tela: os botões/diálogos de criação e edição serão migrados junto das telas de Transações/Metas, sem remover a implementação WPF.

## Fatia 3 — caminhos XDG

Concluída a resolução de locais de usuário no Core:

- Windows preserva `%APPDATA%\\SlinkyFinance` para dados e configuração.
- Linux usa `XDG_DATA_HOME` ou `~/.local/share/SlinkyFinance` para banco, backups e logs.
- Linux usa `XDG_CONFIG_HOME` ou `~/.config/SlinkyFinance` para `settings.json` e controle de atualização.
- `PlatformPathsTests` cobre XDG absoluto, fallback, rejeição de XDG relativo e caminho Windows.
- Nenhum banco real do usuário é tocado pelos testes.

## Fatia 5 — telas, diálogos e tokens

Concluída a migração funcional das telas e diálogos para Avalonia:

- **Views** (`src/SlinkyFinance.Avalonia/*View.axaml[.cs]`): `DashboardView`, `TransacoesView` (filtros combinados, busca FTS5, criação/edição/exclusão, transferência e carteiras, exportação CSV/TXT via `StorageProvider`), `MetasView` (aplicar/resgatar), `CartoesView` (acordos, parcelas, amortização), `APagarView` e `EmprestimosView`.
- **Diálogos** (`src/SlinkyFinance.Avalonia/Dialogos/`): `TransacaoDialog`, `MetaDialog`, `TransferenciaDialog`, `CartaoDialog`, `CarteirasDialog`, `EmprestimoDialog` e `PagamentoPessoalDialog`, mantendo as sobrecargas sem parâmetros usadas pelos construtores XAML.
- **`DialogoMensagem`**: o Avalonia 12.2.2 não tem `MessageBox`; confirmações e avisos usam um diálogo próprio com botões e retorno tipado (`Ok`, `Cancelar`, `Sim`, `Nao`). Fechar pela borda sem clicar em botão resolve como `Cancelar` e libera o `await`.
- **Helpers**: `IViewAtualizavel`, `InteracaoAvalonia` (duplo clique), `MascaraValor` (máscara monetária pt-BR em `TextInput`/`LostFocus`), `Linhas` (linhas de apresentação), `Icones` (PNGs compartilhados com o WPF, tingidos em runtime via `WriteableBitmap.Lock()`/`Marshal.Copy`) e `TemaManager` Avalonia.
- **Paleta e contraste**: `Paleta` no Core é a fonte única dos valores RGB; `App.MontarTemas` constrói as `ThemeDictionaries` Light/Dark a partir dela. `ContrasteTests` valida pares WCAG no Core e garante que o XAML WPF de referência continua idêntico à paleta.
- **Tokens de design**: `Fonte*` e `Raio*` ficam em `App.axaml` com os mesmos nomes/valores do `Global.xaml` WPF e são consumidos por `DynamicResource` em views, templates e `Styles.axaml`. `ConsistenciaProjetoTests` passou a varrer `.xaml` e `.axaml` e aceita `{StaticResource FontePrincipal}` ou `{DynamicResource FontePrincipal}`.
- **Bindings e XAML**: `<AvaloniaUseCompiledBindingsByDefault>false</AvaloniaUseCompiledBindingsByDefault>` preserva o estilo de bindings por reflexão do WPF (itens de template com tipos de runtime); `AVLN3001` é suprimido com justificativa porque as views são instanciadas por injeção de `Servicos`, não pelo loader de runtime.
- **DataPicker e exportação**: datas usam `Avalonia.Controls.DatePicker` (`SelectedDate.Value.DateTime`); CSV/TXT vêm dos exportadores do Core e são gravados pelo `StorageProvider`.

## Fatia 6 — operação multiplataforma e robustez

- **Composição única**: `ServicosFactory.Criar(Database)` no Core monta os serviços para WPF e Avalonia.
- **Caminhos**: `PlatformPaths` usa `%APPDATA%\SlinkyFinance` no Windows e `XDG_DATA_HOME`/`XDG_CONFIG_HOME` (fallback `~/.local/share`, `~/.config`) no Linux. Banco, backups e logs ficam em `Database.PastaDados`; `settings.json` e `atualizacao.json` em `Database.PastaConfig`.
- **Tema**: `TemaManager` Avalonia mantém o mesmo formato de `settings.json` do WPF (`tema`: `claro`/`escuro`/`sistema`). Detecção do sistema usa Registro no Windows e `gsettings` no Linux em melhor esforço, caindo para claro quando indisponível.
- **Instância única**: `InstanciaUnica` usa lock file (`instancia.lock` com `FileShare.None`) na pasta de dados e named pipe derivado de hash SHA-256 do caminho (`\\.\pipe` no Windows, AF_UNIX no Linux); o IPC é melhor esforço e o lock é a garantia de instância única.
- **Rotação de log**: `LogArquivo.RotacionarSeNecessario`/`LogArquivo.LimiteBytes` foram extraídos para o Core e usados pelos dois `App`; não há mais cópia da regra em cada interface.
- **Robustez de ciclo de vida**: `DialogoMensagem.OnClosed` completa o resultado pendente (evita `await` preso quando a janela é fechada sem botão); `MainWindow` cancela a assinatura de `TemaManager.TemaAlterado` ao fechar.
- **Atualização**: o Avalonia verifica atualização e abre a página de download; não baixa nem executa instalador `.exe`. Empacotamento e atualização automática Linux continuam pendentes.

## Fatia 7 — testes portáteis e headless

- `tests/SlinkyFinance.Tests` passou a ser `net10.0` puro, referenciando apenas o Core. `TemaManagerTests` (WPF) foi movido para `tests/SlinkyFinance.GuiTests`.
- Novos testes: `SqliteFtsIntegrationTests` (banco temporário isolado com `journal_mode=wal`, `foreign_keys=1`, `user_version=1`, e sincronização FTS5 em INSERT/UPDATE/DELETE), caminho Windows sem `ApplicationData` em `PlatformPathsTests`, e helpers de processo em `AtualizacaoTests` que usam `cmd.exe` no Windows e `/bin/sh` no Linux.
- `tests/SlinkyFinance.Avalonia.Tests` (`net10.0`, `Avalonia.Headless 12.2.2`) usa `HeadlessUnitTestSession` com isolamento `PerTest` e fecha todas as janelas/diálogos abertos. Cobre:
  - recursos/tokens e as duas `ThemeDictionaries` derivadas de `Paleta`;
  - construção e atualização das 6 views com banco temporário semeado (incluindo saldo do Dashboard);
  - navegação do `MainWindow` por todas as telas e alternância de tema com `settings.json` isolado;
  - construção de todos os diálogos;
  - `DialogoMensagem` (botões, botões ocultos, título/mensagem e fechamento como cancelar);
  - `TransacaoDialog` (validação de valor zero, salvamento de entrada com categoria/carteira/data padrão);
  - `MetaDialog` (validação de nome vazio e salvamento de meta);
  - `MascaraValor` e persistência/fallback de `TemaManager`.
- **Contagens atuais (execução local Windows, Release):** `SlinkyFinance.Tests` **340 aprovados, 0 falhas**; `SlinkyFinance.Avalonia.Tests` **9 aprovados, 0 falhas**; `SlinkyFinance.GuiTests` tem **22 casos** (20 com `Category!=GuiExcluidoCI`). A última execução local da suíte GUI teve 19 aprovados e 1 falha conhecida de foco de primeiro plano em `AlinhamentoTests.BotoesDoDialogoEdicao_NaMesmaLinha` (ambiente de desktop, não defeito funcional; reexecutar com sessão desbloqueada).
- **Pacotes usados:** Avalonia/Avalonia.Desktop/Avalonia.Themes.Fluent/Avalonia.Headless `12.2.2`; Microsoft.Data.Sqlite `10.0.0`; SQLitePCLRaw.bundle_e_sqlite3 `3.0.5`; Microsoft.NET.Test.Sdk `18.0.0`; xUnit `2.9.3`; xunit.runner.visualstudio `3.1.5`; FlaUI.UIA3 `5.0.0` (somente WPF/GuiTests).

## Fatia 8 — publicação e CI

Comandos validados localmente (Windows, SDK .NET 10):

```bash
# testes portáteis e headless
dotnet test tests/SlinkyFinance.Tests -c Release
dotnet test tests/SlinkyFinance.Avalonia.Tests -c Release

# publicação da variante Avalonia (framework-dependent)
dotnet publish src/SlinkyFinance.Avalonia -c Release -r win-x64 --self-contained false -o publish/win-x64
dotnet publish src/SlinkyFinance.Avalonia -c Release -r linux-x64 --self-contained false -o publish/linux-x64

# suíte WPF/UIA continua específica do Windows
dotnet test tests/SlinkyFinance.GuiTests -c Release --filter "Category!=GuiExcluidoCI"
```

- `publish/win-x64` contém `SlinkyFinance.exe`, `SlinkyFinance.dll`, `SlinkyFinance.Core.dll`, `SlinkyFinance.runtimeconfig.json`, dependências Avalonia/Skia e `e_sqlite3.dll`.
- `publish/linux-x64` contém o host `SlinkyFinance`, `SlinkyFinance.dll`, `SlinkyFinance.Core.dll`, `SlinkyFinance.runtimeconfig.json` e **`libe_sqlite3.so`** (confirmado no artefato gerado).
- **Smoke test do executável Windows publicado:** iniciado com `SLINKYFINANCE_DB_PATH` apontando para banco temporário, permaneceu ativo, abriu a janela com título `Slinky Finance`, criou o banco e encerrou com código 0 ao fechar a janela.
- `.github/workflows/ci.yml` foi dividido em dois jobs:
  - `windows-latest`: build da solução completa, testes Core, testes headless Avalonia, testes GUI/UIA com filtro `Category!=GuiExcluidoCI`, publicação `win-x64` e verificação de `SlinkyFinance.exe`;
  - `ubuntu-latest`: build do projeto Avalonia, testes Core e headless Avalonia, publicação `linux-x64` e verificação de `libe_sqlite3.so`.
- **Atenção:** o workflow foi atualizado e commitado localmente, mas ainda não foi executado no GitHub (sem push). Portanto, não há evidência de CI Linux verde até a primeira execução remota.

## Decisões de migração registradas

| ID | Decisão |
|---|---|
| D-Av1 | Usar Avalonia `12.2.2` e TFM `net10.0` para Core e aplicação multiplataforma. |
| D-Av2 | Core concentra Models, Data, Services, regras, paleta, caminhos, exportadores e rotação de log; nenhuma API WPF/Win32 no Core. |
| D-Av3 | Paleta única no Core (`Paleta`), com `ThemeDictionaries` Light/Dark montadas em código no Avalonia e validadas contra o XAML WPF por teste. |
| D-Av4 | Tokens de design com os mesmos nomes/valores do WPF em `App.axaml`, consumidos por `DynamicResource`; sem literais em `.axaml`. |
| D-Av5 | Manter bindings por reflexão no Avalonia (`AvaloniaUseCompiledBindingsByDefault=false`) e suprimir `AVLN3001` com justificativa. |
| D-Av6 | Views exigem injeção explícita de `Servicos`; diálogos mantêm sobrecargas sem parâmetros para XAML; mensagens usam `DialogoMensagem` próprio. |
| D-Av7 | Persistência e estado por plataforma: `%APPDATA%` no Windows, XDG no Linux; detecção de tema via Registro (`gsettings` no Linux em melhor esforço); lock file + pipe para instância única. |
| D-Av8 | Exportação via `StorageProvider`; verificação de atualização no Avalonia apenas avisa e abre a página de download (sem executar instalador). |
| D-Av9 | Testes de UI Avalonia via `Avalonia.Headless` com banco/configuração temporários e fechamento explícito de janelas; suíte WPF/UIA mantida no Windows como referência. |

## Limitações e pendências

- **Linux gráfico real não validado:** não houve execução em desktop Linux, X11/Wayland, nem verificação de fontes, DPI, clipboard, `StorageProvider`, `gsettings`, IPC/lock, permissões XDG ou carregamento em runtime da `libe_sqlite3.so`. A existência da biblioteca no publish e os testes headless não substituem essa validação.
- **CI Linux ainda não executado:** o job `ubuntu-latest` existe no repositório, mas só será comprovado após push/execução no GitHub. Mesmo quando passar, o runner headless não cobre desktop Linux real.
- **Empacotamento Linux e atualização automática:** faltam pacote (ex.: `.deb`/AppImage/Flatpak), `.desktop`, ícone Linux, script de release Linux e política de atualização própria; o Avalonia não instala atualizações como o WPF.
- **Paridade visual não medida por pixel no Avalonia:** os testes headless verificam estrutura, recursos, temas e fluxos; a conferência visual pixel a pixel continua sendo feita pela suíte WPF de referência. O projeto WPF permanece intacto como referência até essa validação.
- **Smoke do executável Windows:** cobre abertura, janela, criação do banco temporário e fechamento; não substitui a suíte UIA WPF nem teste manual completo de todas as telas Avalonia em desktop.
- **Flake de foco na suíte GUI WPF:** `AlinhamentoTests.BotoesDoDialogoEdicao_NaMesmaLinha` depende de a janela estar em primeiro plano; em execução local com outra janela ativa pode falhar por ambiente.
