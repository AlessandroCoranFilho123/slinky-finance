# Slinky Finance

Slinky Finance é um aplicativo desktop de controle financeiro pessoal para Windows e Linux (em preparação): transações, carteiras, metas, compras parceladas no cartão e empréstimos — com busca textual, filtros, exportação e tema claro/escuro.

A versão 3.x é uma **reescrita completa em C# / .NET 10**: a UI WPF é a referência Windows e a UI Avalonia é a variante multiplataforma (Windows/Linux, com o Linux em preparação). A versão anterior era JavaFX e foi substituída por um aplicativo nativo mais leve: sem JVM, inicialização praticamente instantânea e distribuição em um único executável. O estado atual está em [docs/ARQUITETURA.MD](docs/ARQUITETURA.MD); as pendências ativas, incluindo a validação em Linux, estão em [docs/PENDENCIAS.MD](docs/PENDENCIAS.MD); o histórico da migração está em [docs/auditorias/MIGRACAO_AVALONIA.MD](docs/auditorias/MIGRACAO_AVALONIA.MD).

## Funcionalidades

- **Transações** — entradas e saídas com 13 categorias, comentário, data e carteira; edição e exclusão com duplo clique.
- **Carteiras** — Banco e Dinheiro físico com saldo inicial editável e transferências entre elas, com validação de saldo.
- **Metas** — acompanhamento de progresso com barra colorida; aplicar/resgatar dinheiro de uma meta gera transações automáticas, com limites ao restante e ao saldo disponível.
- **Cartão de crédito** — acordos com entrada × parcelas (a saída no cadastro é só da entrada; as parcelas debitam quando pagas, validando saldo), amortização (quitar a última adiantada com desconto) e status de vencimento (verde / laranja / vermelho).
- **Empréstimos** — registros separados entre "Emprestei pra alguém" e "Pedi emprestado", com totais por tipo; opção **somente anotação** (sem gerar movimentação na carteira) para dívidas cujo dinheiro já saiu por outra transação — ex.: divisão de uma compra já lançada.
- **A pagar** — compromissos recorrentes fora de banco/cartão (ex.: dividir streaming com amigos): anota quem você precisa pagar, marca como pago (gera a saída e avança o vencimento em um mês) e pausa sem perder o histórico.
- **Lembretes** — banner "Próximos pagamentos" no dashboard reúne o que vence em até 7 dias (vencidos incluídos): parcelas do cartão e compromissos "A pagar".
- **Dashboard** — saldo total, receitas e despesas do mês, saldos por carteira, transações recentes e metas.
- **Busca e filtros** — busca textual sem acento com prefixo (FTS5) combinada com tipo, categoria e período.
- **Exportação** — transações filtradas em `.csv` e `.txt`.
- **Temas** — claro e escuro (segue o sistema por padrão), com persistência da escolha.

## Instalação

**Windows 10/11:** baixe o instalador `SlinkyFinance-Setup-<versão>.exe` (atalhos e desinstalador) na [página de releases](https://github.com/AlessandroCoranFilho123/slinky-finance/releases/latest). A partir da 3.4.0 o aplicativo também se atualiza sozinho (verificação diária). Testado no Windows 10; Windows 11 suportado pelo runtime, mas sem teste próprio.

**Linux:** ainda não há pacote Linux publicado (`.deb`/AppImage/Flatpak, `.desktop` e ícone pendentes) nem validação de execução em desktop Linux real. O código-fonte já compila e publica para `linux-x64` (ver Desenvolvimento), incluindo `libe_sqlite3.so`; o empacotamento e a validação gráfica em Linux estão pendentes.

<p align="center">
  <a href="https://github.com/AlessandroCoranFilho123/slinky-finance/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/AlessandroCoranFilho123/slinky-finance/ci.yml?label=CI&style=for-the-badge" alt="CI"></a>
  <a href="https://github.com/AlessandroCoranFilho123/slinky-finance"><img src="https://img.shields.io/badge/GitHub-%23121011.svg?logo=github&logoColor=white&style=for-the-badge" alt="GitHub"></a>
  <a href="https://slinky-finance-site-seven.vercel.app/"><img src="https://img.shields.io/badge/site-no%20ar-3D5BE0?style=for-the-badge" alt="Site"></a>
</p>

> O antivirus pode pedir confirmação na primeira execução por se tratar de um executável novo. O primeiro início também extrai bibliotecas nativas para uma pasta temporária e é um pouco mais lento; nas próximas execuções a inicialização é praticamente imediata.

## Dados

Os dados ficam em banco SQLite local:

```text
Windows: %APPDATA%\SlinkyFinance\financas.db
Linux:   $XDG_DATA_HOME/SlinkyFinance/financas.db
         (ou ~/.local/share/SlinkyFinance/financas.db)
```

No Windows, na primeira execução após o rebrand, o aplicativo copia automaticamente a pasta de dados da versão anterior para a nova; a pasta antiga é preservada como salvaguarda.

O schema é o mesmo da versão JavaFX: **quem já usava a versão 2.x mantém transações, metas, carteiras, compras no cartão e empréstimos sem migração manual**. O aplicativo aplica automaticamente as migrations incrementais em bancos antigos.

Preferências de tema (`settings.json`) ficam em `%APPDATA%\SlinkyFinance` no Windows e em `$XDG_CONFIG_HOME/SlinkyFinance` (ou `~/.config/SlinkyFinance`) no Linux; para desenvolvimento, use `SLINKYFINANCE_DB_PATH` para apontar o banco.

## Segurança

O banco é um arquivo local protegido pelas permissões do usuário no sistema operacional. A camada de banco usa `PRAGMA foreign_keys`, WAL, `secure_delete` e consultas parametrizadas. Detalhes em [docs/SECURITY.MD](docs/SECURITY.MD); pendências de segurança em [docs/PENDENCIAS.MD](docs/PENDENCIAS.MD).

## Desenvolvimento

Requisitos: [.NET SDK 10 ou superior](https://dotnet.microsoft.com/download) (alvo `net10.0` no Core e no Avalonia; `net10.0-windows` no WPF e nos testes GUI).

```bash
# rodar a UI WPF de referência (Windows)
dotnet run --project src/SlinkyFinance

# rodar a UI Avalonia (Windows/Linux)
dotnet run --project src/SlinkyFinance.Avalonia

# testes: 342 Core + 11 headless Avalonia + 22 casos GUI WPF (20 no filtro do CI)
# mapa "classe de bug → teste" em docs/REGRESSAO.MD
dotnet test tests/SlinkyFinance.Tests -c Release
dotnet test tests/SlinkyFinance.Avalonia.Tests -c Release
dotnet test tests/SlinkyFinance.GuiTests -c Release

# publicar a variante Avalonia (framework-dependent)
dotnet publish src/SlinkyFinance.Avalonia -c Release -r win-x64 --self-contained false -o publish/win-x64
dotnet publish src/SlinkyFinance.Avalonia -c Release -r linux-x64 --self-contained false -o publish/linux-x64

# publicar executável único autocontido WPF (win-x64)
dotnet publish src/SlinkyFinance -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:PublishReadyToRun=true \
  -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

O `publish/linux-x64` inclui `libe_sqlite3.so`; o `publish/win-x64` inclui `SlinkyFinance.exe` e `e_sqlite3.dll`. O CI (`.github/workflows/ci.yml`) tem jobs `windows-latest` e `ubuntu-latest`; o job Linux ainda não foi executado no GitHub até a primeira publicação.

Para publicar uma versão completa (bump, testes, push e release no GitHub com
o instalador e os hashes — o app se auto-atualiza a partir da release), use
`powershell -File setup/Publicar.ps1 -Versao X.Y.Z` (fluxo WPF/Inno Setup); detalhes em
`docs/ARQUITETURA.MD` (Publicação). Empacotamento e atualização automática Linux estão pendentes.

Para apontar o aplicativo para outro banco durante o desenvolvimento:

```bash
SLINKYFINANCE_DB_PATH=C:\caminho\para\teste.db dotnet run --project src/SlinkyFinance
SLINKYFINANCE_DB_PATH=/tmp/teste.db dotnet run --project src/SlinkyFinance.Avalonia
```

## Estrutura

```
src/SlinkyFinance.Core/       núcleo compartilhado (net10.0)
├── Data/                    acesso ao SQLite (Database + repositórios)
├── Models/                  registros de domínio e enums
├── Services/                regras de negócio, parsing monetário e exportadores
├── Paleta.cs                paleta única (RGB + contraste)
├── PlatformPaths.cs         %APPDATA% / XDG
└── LogArquivo.cs            rotação de log
src/SlinkyFinance/            UI WPF de referência (net10.0-windows)
├── Themes/                  paletas, estilos e templates WPF
├── Views/                   janela principal, visões e diálogos
└── Assets/                  ícones
src/SlinkyFinance.Avalonia/   UI Avalonia multiplataforma (net10.0)
├── Themes/Styles.axaml      estilos sobre FluentTheme
├── Dialogos/                diálogos (inclui DialogoMensagem)
└── *View.axaml[.cs]         telas e helpers
tests/SlinkyFinance.Tests/           Core (negócio, dados, exportação, caminhos)
tests/SlinkyFinance.Avalonia.Tests/  UI Avalonia headless
tests/SlinkyFinance.GuiTests/        UI WPF via UIA/FlaUI (Windows)
docs/                                arquitetura, decisões, pendências, segurança e histórico de auditorias
```

## Tecnologias

- C# 14 / .NET 10
- WPF (referência Windows) e Avalonia 12.2.2 (multiplataforma)
- SQLite via Microsoft.Data.Sqlite (FTS5 para busca textual)
- xUnit + Avalonia.Headless + FlaUI (testes)

## Status do projeto

Projeto acadêmico em evolução. A versão 3.x cobre o mesmo conjunto de funcionalidades da 2.x, com correções de bugs de parsing monetário, atomicidade transacional nas operações compostas e interface redesenhada (temas claro/escuro, calendário para datas). Incorpora a triagem integral de uma auditoria externa estática (37 achados - `docs/auditorias/AUDITORIA_INTERNA/TRIAGEM_EXTERNA.MD`), rodadas de auditoria internas (ver `docs/auditorias/AUDITORIA_INTERNA/`) e a reconciliação de 11/12/2026 (`docs/auditorias/AUDITORIA_2026_12/`), que fechou as correções pendentes (integridade transação↔origem, FKs no banco, atualização por instalador segura). A migração para Avalonia está registrada em [docs/auditorias/MIGRACAO_AVALONIA.MD](docs/auditorias/MIGRACAO_AVALONIA.MD); **a execução gráfica em Linux real ainda não foi validada** e o Linux não deve ser anunciado como suporte completo até essa validação. Veja [docs/ARQUITETURA.MD](docs/ARQUITETURA.MD) para a arquitetura atual, [docs/PENDENCIAS.MD](docs/PENDENCIAS.MD) para as pendências ativas e [docs/auditorias/PORTABILIDADE_LINUX.MD](docs/auditorias/PORTABILIDADE_LINUX.MD) para a auditoria histórica.

## Backup automático

A cada dia de uso o aplicativo gera um snapshot do banco em `PastaDados/backups` (`%APPDATA%\SlinkyFinance\backups` no Windows; `$XDG_DATA_HOME/SlinkyFinance/backups` ou `~/.local/share/SlinkyFinance/backups` no Linux; retenção de 7 cópias), usando a API de backup online do SQLite. Para restaurar: feche o aplicativo e copie um snapshot de volta para `PastaDados/financas.db`.

## Capturas de tela

Capturas atuais geradas pela suíte `CapturaTests` (temas escuro e claro; conjunto completo em `docs/imagens/`):

<p align="center">
  <img src="docs/imagens/01-dashboard-escuro.png" width="820" alt="Início">
  <img src="docs/imagens/02-transacoes-escuro.png" width="820" alt="Transações">
</p>
<p align="center">
  <img src="docs/imagens/06-dialogo-nova-transacao-escuro.png" width="420" alt="Nova transação">
  <img src="docs/imagens/08-dialogo-nova-meta-escuro.png" width="420" alt="Nova meta">
</p>
