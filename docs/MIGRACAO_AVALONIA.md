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

## Próximas fatias

1. Extrair Core e fazer WPF/testes referenciarem o Core.
2. Criar shell Avalonia mínimo, compilável em Windows/Linux, com FluentTheme e identidade Slinky Finance.
3. Implementar resolução de caminhos XDG no Core e cobrir Windows/Linux com testes.
4. Migrar navegação e Dashboard, depois telas/diálogos por grupo funcional.
5. Adicionar testes headless Avalonia, CI Windows/Linux e publicação `win-x64`/`linux-x64`.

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
