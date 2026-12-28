# Auditoria de portabilidade Linux

> **Atualização pós-migração Avalonia (26/12/2026):** esta auditoria descreve o baseline histórico `5c13d0b` (somente WPF) e foi preservada como registro. O estado atual já tem `SlinkyFinance.Core` (`net10.0`), aplicação Avalonia `SlinkyFinance.Avalonia` com views/diálogos portados, caminhos XDG, instância única por lock/pipe, exportação via `StorageProvider`, publicação `linux-x64` com `libe_sqlite3.so`, testes headless Avalonia e job `ubuntu-latest` no CI. O que **ainda não está validado** é a execução gráfica em Linux real (X11/Wayland, fontes, DPI, clipboard, `StorageProvider`, `gsettings`, permissões XDG, carregamento em runtime da `libe_sqlite3.so`), o job Linux no GitHub (sem push até o momento), empacotamento Linux (`.desktop`, ícone, `.deb`/AppImage/Flatpak) e atualização automática Linux. Enquanto isso, o suporte Linux deve ser tratado como **em preparação**, não como release Linux validada. Detalhes em [MIGRACAO_AVALONIA.MD](MIGRACAO_AVALONIA.MD) e [ARQUITETURA.MD](../ARQUITETURA.MD).

## Escopo e baseline

- **Repositório:** Slinky Finance, `HEAD 5c13d0b`.
- **Versão declarada:** 3.7.0 em `src/SlinkyFinance/SlinkyFinance.csproj:13`.
- **Ambiente da verificação:** Windows 10 x64, .NET SDK 11.0.101.
- **Escopo:** verificar se o estado atual permite uma release Windows e uma release Linux, separando evidência do repositório de hipóteses de implementação.
- **Limitação:** não há Linux real ou sessão gráfica Linux disponível nesta execução; portanto, nenhum comportamento Linux foi marcado como validado apenas por inspeção.

## Veredito

**Suporte Linux atual: nenhum para o produto executável.** O projeto é uma aplicação desktop WPF compilada para `net10.0-windows`; a tentativa de publicar para `linux-x64` falha antes da compilação. O código de domínio, serviços e SQLite tem partes reaproveitáveis, mas isso não constitui suporte Linux da aplicação: a GUI, inicialização, tema, integração nativa, exportação por diálogo, atualização e empacotamento são Windows-specific.

O caminho de menor risco é manter o núcleo de negócio/persistência e substituir a camada WPF por uma GUI multiplataforma (por exemplo, Avalonia), abstraindo armazenamento de dados, tema, diálogos, atualização e empacotamento por sistema operacional.

## Matriz de achados

| Área | Status | Evidência no repositório | Ação |
|---|---|---|---|
| Tipo de aplicação | **Bloqueador** | `src/SlinkyFinance/SlinkyFinance.csproj:4-6` define `WinExe`, `net10.0-windows` e `UseWPF`; `README.md:3-5` identifica WPF | Adotar toolkit de desktop com backend Linux e retirar a dependência de WPF da aplicação Linux |
| Runtime/toolchain | **Bloqueador** | `src/SlinkyFinance/SlinkyFinance.csproj:5-6`; os três projetos de teste também usam `net10.0-windows` e `UseWPF` em `tests/*/*.csproj:4-5` | .NET 10 pode continuar sendo o runtime do núcleo; a GUI precisa de um toolkit que suporte Linux e de publicação `linux-x64`/`linux-arm64` conforme a matriz escolhida |
| Nomes e caminhos do código | **Ajuste necessário** | `Database.cs:65-77` usa `Path.Combine`; não foram encontrados caminhos absolutos no código de produção. Porém `README.md:40,47,79` documenta `%APPDATA%` e `C:\...` | Manter APIs de caminho no código e documentar `XDG_CONFIG_HOME`/`XDG_DATA_HOME` para Linux; remover exemplos Windows-only da seção comum |
| Separadores e case | **OK / não bloqueador** | `SlinkyFinance.csproj:11,40-41` usa barras invertidas em propriedades MSBuild; referências de recursos verificadas por varredura correspondem aos nomes versionados, incluindo `Assets/icons` e `Themes/Palette.*.xaml` | Normalizar para `/` em novos arquivos de projeto e manter uma verificação de referências case-sensitive no CI Linux |
| Finais de linha e encoding | **Ajuste necessário** | `git ls-files --eol` mostra mistura de LF/CRLF e arquivos mixed, inclusive `src/SlinkyFinance/Views/SeletorData.xaml.cs`; não há política `.gitattributes` versionada | Definir `.gitattributes` com LF para código, YAML e shell; normalizar gradualmente sem misturar uma grande refatoração |
| Sistema de arquivos e permissões | **Ajuste necessário** | `Database.cs:76-81` depende de `Environment.SpecialFolder.ApplicationData`; `AtualizacaoService.cs:106-107` usa `Path.GetTempPath`; todos os arquivos versionados verificados têm modo `100644` | Implementar uma política XDG explícita e um launcher/pacote Linux; validar permissões de criação, lock, backup e execução em Linux real |
| Scripts e build | **Bloqueador** | `.github/workflows/ci.yml:11` usa `windows-latest`; `setup/Publicar.ps1:1-3,55-58,87-90` depende de PowerShell, Inno Setup e `win-x64`; não existe script `.sh` nem alvo Linux | Criar workflow Linux, script de publicação Linux e artefato Linux independente do Inno Setup |
| GUI e janelas | **Bloqueador** | `src/SlinkyFinance` contém WPF em todas as telas; `MainWindow.xaml:1` é `Window`; `TransacoesView.xaml.cs:123-135` usa `Microsoft.Win32.SaveFileDialog` | Migrar Views/XAML e diálogos para toolkit multiplataforma; substituir os diálogos nativos por abstração suportada no Linux |
| Integração nativa | **Bloqueador** | `Views/JanelaNativa.cs:14-24` importa `dwmapi.dll` e `user32.dll`; `Themes/TemaManager.cs:3,53-55` lê o Registro do Windows | Encapsular integração de janela/tema por plataforma; para Linux usar APIs do toolkit/desktop e não chamar Win32/Registry |
| Atualização automática | **Bloqueador** | `AtualizacaoService.cs:136` baixa nome terminado em `.exe`; `:179-183` inicia instalador com `UseShellExecute`; `MainWindow.xaml.cs:48-157` coordena instalador; `setup/SlinkyFinance.iss:32-45` é Inno Setup | Separar canais/artefatos por SO. Para Linux escolher política explícita: pacote do sistema/Flatpak/AppImage, atualização externa ou atualização própria segura |
| Rede e serviços | **Ajuste necessário** | `AtualizacaoService.cs:30-31,45-57` usa HTTPS/HttpClient para GitHub; não foram encontrados `ServiceBase`, `sc.exe`, sockets locais ou pipes nomeados | A rede é genericamente portátil; revisar apenas o updater e certificados no formato de distribuição Linux. Não há serviço Linux a migrar para systemd |
| Banco e persistência | **Ajuste necessário** | `csproj:28-31` referencia `Microsoft.Data.Sqlite` e `SQLitePCLRaw.bundle_e_sqlite3`; `Database.cs:35-38,159-163` cria SQLite, WAL e pragmas; `Database.cs:65-77` escolhe a pasta de dados Windows | Reaproveitar o banco, migrações e serviços; definir local XDG e validar locks/WAL/permissões em Linux. A existência do pacote SQLite não prova que a aplicação WPF publique ou execute em Linux |
| Recursos e dependências | **Ajuste necessário** | `csproj:11-12,40-41` usa ícone `.ico`, manifesto Windows e recursos WPF; `tests/SlinkyFinance.GuiTests/*.csproj:12` usa `FlaUI.UIA3` | Manter PNGs quando compatíveis, gerar ícone Linux e remover/condicionar `.ico`, manifesto e FlaUI da variante Linux |
| Testes e verificação | **Bloqueador de evidência** | `ci.yml:20-27` só executa Windows; `tests/SlinkyFinance.Tests/AtualizacaoTests.cs:26-27` inicia `cmd.exe`; `tests/SlinkyFinance.GuiTests/Foco.cs` importa `user32.dll` | Adicionar testes de negócio em Linux e GUI Linux. Não declarar suporte Linux sem build e execução em runner Linux |

## Evidências executáveis

### Build Windows

Comando:

```text
dotnet build SlinkyFinance.slnx -c Release --no-restore
```

Resultado: **passou**, 0 avisos e 0 erros. Isso confirma o baseline Windows, não portabilidade Linux.

### Publicação Linux

Comando:

```text
dotnet publish src/SlinkyFinance -c Release -r linux-x64 --self-contained false -o %TEMP%\slinkyfinance-linux-audit --no-restore
```

Resultado: **falhou com NETSDK1047**: o arquivo de ativos não possui o destino `net10.0-windows/linux-x64`. O projeto não declara um TFM/RID Linux compatível; portanto, a release Linux não pode ser gerada no estado atual.

### Testes de negócio

Foram tentados:

```text
dotnet test tests/SlinkyFinance.Tests -c Release --no-build
dotnet test tests/SlinkyFinance.Tests -c Release --no-build --filter "FullyQualifiedName~ValorMonetarioTests"
dotnet test tests/SlinkyFinance.Tests -c Release --no-build --filter "FullyQualifiedName~DatabaseTests"
dotnet test tests/SlinkyFinance.Tests -c Release --no-build --filter "FullyQualifiedName~AtualizacaoTests"
```

Resultado: **inconclusivo/falhou no ambiente atual**. O `vstest` não conseguiu se conectar ao `testhost` após 90 segundos, inclusive com filtro de uma única classe. Nenhuma contagem de testes verdes foi usada como evidência. A tentativa também revelou um teste explicitamente Windows-only em `AtualizacaoTests.cs:26-27`, que usa `cmd.exe`.

### Varreduras estáticas

- Não foram encontrados scripts shell Linux, targets `linux-x64`, `RuntimeIdentifiers` Linux ou job `ubuntu-latest` no repositório.
- As referências de imagens e dicionários XAML verificadas correspondem aos caminhos versionados, sem divergência de capitalização detectada.
- A composição de caminhos de produção usa predominantemente `Path.Combine`/`Path.GetTempPath`; os problemas principais são os diretórios Windows documentados e os artefatos `.exe`, não concatenação manual de `\\` no domínio.
- Não foram encontrados serviços Windows (`ServiceBase`, `sc.exe`), SQL Server/LocalDB, COM ou DPAPI no código analisado.

## Dependências por sistema operacional

### Windows atual

- .NET 10 com TFM `net10.0-windows`.
- WPF e `Microsoft.WindowsDesktop.App`.
- Win32: `user32.dll` e `dwmapi.dll`.
- Registro do Windows para detectar modo escuro.
- `SaveFileDialog` de `Microsoft.Win32`.
- Inno Setup 6 e PowerShell para instalador/publicação.
- FlaUI UIA3 e entrada `user32.dll` nos testes GUI.

### Linux necessário para uma futura release

O runtime .NET sozinho não basta para este executável, porque WPF não é a camada de janela Linux da aplicação. A release precisa de:

1. um toolkit GUI multiplataforma escolhido e suportado no Linux;
2. publicação para RID Linux e teste em pelo menos um ambiente gráfico suportado;
3. política XDG para configuração, dados, logs, backups e temporários;
4. empacotamento Linux e ícones/desktop entry;
5. CI Linux com restore, build, testes e, se houver GUI, sessão virtual ou runner gráfico;
6. estratégia de atualização que não tente executar um instalador `.exe`.

## Plano priorizado para suporte total

### P0 — remover o bloqueio de plataforma

1. Extrair Models, Data e Services para uma camada sem WPF, preferencialmente um projeto de biblioteca com TFM portátil.
2. Escolher e migrar a GUI para um toolkit Linux/Windows, preservando a composição de serviços e os testes de regras.
3. Isolar `JanelaNativa`, `TemaManager` (Registro), `SaveFileDialog`, mutex e atualização atrás de serviços por plataforma.

### P1 — dados, distribuição e atualização

1. Implementar resolução XDG: configuração em `XDG_CONFIG_HOME`/`~/.config`, dados em `XDG_DATA_HOME`/`~/.local/share` e temporários em `TMPDIR`/`/tmp`, com override de teste.
2. Definir importação explícita do banco Windows de `%APPDATA%` para o diretório Linux; não assumir que a migração de pasta antiga deve ocorrer automaticamente entre sistemas.
3. Adicionar publicação `linux-x64` (e decidir se `linux-arm64` será suportado), ícone Linux e desktop entry.
4. Criar artefato Linux separado do instalador Inno e revisar a autoatualização para não baixar/executar `.exe`.

### P2 — validação contínua

1. Adicionar jobs `ubuntu-latest` para restore, build e testes de negócio.
2. Substituir testes que usam `cmd.exe`, `user32.dll` ou executável `.exe` por abstrações testáveis; manter testes Windows específicos condicionados ao runner Windows.
3. Adicionar teste de caminho case-sensitive, diretórios sem existência prévia, permissões, lock/WAL, backup e migração de banco.
4. Executar GUI Linux em ambiente gráfico real ou virtual e validar escala/DPI, fontes, clipboard, drag-and-drop, diálogos, notificações e atalhos.

## Riscos e limitações remanescentes

- O banco SQLite e o código de serviços podem ser reaproveitáveis, mas não há evidência de execução Linux nesta revisão.
- O mapeamento efetivo de `Environment.SpecialFolder.ApplicationData` para XDG não foi validado em Linux; atualmente não há suporte explícito a `XDG_*`.
- WPF, recursos `pack://`, templates e controles atuais não devem ser tratados como portáveis para Linux.
- O arquivo `.ico` e o manifesto `app.manifest` são adequados ao Windows, mas não substituem metadados Linux de desktop.
- Os testes GUI atuais não medem Wayland/X11, gerenciadores de janela, fontes, clipboard, DPI ou file chooser Linux.
- A publicação self-contained Linux, carregamento da biblioteca nativa SQLite em Linux, criação do banco, backup, locks e migrações permanecem **não verificados**.
- Não há necessidade identificada de `systemd` para o produto atual, pois o aplicativo não é um serviço; isso muda somente se a arquitetura ganhar um daemon ou sincronização em segundo plano.

## Conclusão operacional

O estado atual deve continuar sendo anunciado como **Windows-only**. Para entregar uma release Linux, a primeira mudança necessária é de plataforma de GUI, não apenas adicionar `-r linux-x64` ao comando de publicação. A maior parte de Models/Services/Data pode formar a base compartilhada, mas a migração só estará concluída após evidência de build, testes e execução gráfica em Linux.
