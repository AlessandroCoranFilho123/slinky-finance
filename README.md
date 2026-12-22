# Slinky Finance

Slinky Finance é um aplicativo desktop **para Windows** de controle financeiro pessoal: transações, carteiras, metas, compras parceladas no cartão e empréstimos — com busca textual, filtros, exportação e tema claro/escuro.

A versão 3.x é uma **reescrita completa em C# / WPF (.NET 10)**. A versão anterior era JavaFX e foi substituída por um aplicativo nativo mais leve: sem JVM, inicialização praticamente instantânea e distribuição em um único executável.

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

Disponível somente para Windows 10/11.

Baixe o instalador `SlinkyFinance-Setup-<versão>.exe` (atalhos e desinstalador) na [página de releases](https://github.com/AlessandroCoranFilho123/slinky-finance/releases/latest). A partir da 3.4.0 o aplicativo também se atualiza sozinho (verificação diária). Testado no Windows 10; Windows 11 suportado pelo runtime, mas sem teste próprio.

<p align="center">
  <a href="https://github.com/AlessandroCoranFilho123/slinky-finance/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/AlessandroCoranFilho123/slinky-finance/ci.yml?label=CI&style=for-the-badge" alt="CI"></a>
  <a href="https://github.com/AlessandroCoranFilho123/slinky-finance"><img src="https://img.shields.io/badge/GitHub-%23121011.svg?logo=github&logoColor=white&style=for-the-badge" alt="GitHub"></a>
  <a href="https://slinky-finance-site-seven.vercel.app/"><img src="https://img.shields.io/badge/site-no%20ar-3D5BE0?style=for-the-badge" alt="Site"></a>
</p>

> O antivirus pode pedir confirmação na primeira execução por se tratar de um executável novo. O primeiro início também extrai bibliotecas nativas para uma pasta temporária e é um pouco mais lento; nas próximas execuções a inicialização é praticamente imediata.

## Dados

Os dados ficam em banco SQLite local:

```text
%APPDATA%\SlinkyFinance\financas.db
```

Na primeira execução após o rebrand, o aplicativo copia automaticamente a pasta de dados da versão anterior para a nova; a pasta antiga é preservada como salvaguarda.

O schema é o mesmo da versão JavaFX: **quem já usava a versão 2.x mantém transações, metas, carteiras, compras no cartão e empréstimos sem migração manual**. O aplicativo aplica automaticamente as migrations incrementais em bancos antigos.

Preferências de tema ficam em `%APPDATA%\SlinkyFinance\settings.json`.

## Segurança

O banco é um arquivo local protegido pelas permissões do seu perfil do Windows. A camada de banco usa `PRAGMA foreign_keys`, WAL, `secure_delete` e consultas parametrizadas. Detalhes e próximos passos em [docs/SECURITY.md](docs/SECURITY.md).

## Desenvolvimento

Requisitos: [.NET SDK 10 ou superior](https://dotnet.microsoft.com/download) (o projeto foi desenvolvido com o SDK 11 RC, alvo `net10.0-windows`).

```bash
# restaurar e rodar
dotnet run --project src/SlinkyFinance

# testes (309 unitários + 15 de interface; o mapa "classe de bug → teste" está em docs/REGRESSAO.md)
dotnet test tests/SlinkyFinance.Tests
dotnet test tests/SlinkyFinance.GuiTests

# publicar executável único autocontido (win-x64)
dotnet publish src/SlinkyFinance -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:PublishReadyToRun=true \
  -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

Para publicar uma versão completa (bump, testes, push e release no GitHub com
o instalador e os hashes — o app se auto-atualiza a partir da release), use
`powershell -File setup/Publicar.ps1 -Versao X.Y.Z`; detalhes em
`docs/ARQUITETURA.md` (Publicação).

Para apontar o aplicativo para outro banco durante o desenvolvimento:

```bash
SLINKYFINANCE_DB_PATH=C:\caminho\para\teste.db dotnet run --project src/SlinkyFinance
```

## Estrutura

```
src/SlinkyFinance/            aplicativo WPF
├── Data/                    acesso ao SQLite (Database + repositórios)
├── Models/                  registros de domínio e enums
├── Services/                regras de negócio, parsing monetário e exportadores
├── Themes/                  paletas clara/escura, estilos e templates
├── Views/                   janela principal, visões e diálogos
└── Assets/                  ícones
tests/SlinkyFinance.Tests/    testes de negócio, dados e exportação
docs/                        arquitetura e segurança
```

## Tecnologias

- C# 14 / .NET 10 (WPF)
- SQLite via Microsoft.Data.Sqlite (FTS5 para busca textual)
- xUnit para testes

## Status do projeto

Projeto acadêmico em evolução. A versão 3.x cobre o mesmo conjunto de funcionalidades da 2.x, com correções de bugs de parsing monetário, atomicidade transacional nas operações compostas e interface redesenhada (temas claro/escuro, calendário para datas). Incorpora a triagem integral de uma auditoria externa estática (37 achados - `docs/auditoria/TRIAGEM_EXTERNA.md`), rodadas de auditoria internas (ver `docs/auditoria/`) e a reconciliação de 11/12/2026 (`docs/auditoria-2026-12/`), que fechou as correções pendentes (integridade transação↔origem, FKs no banco, atualização por instalador segura). Veja [docs/ARQUITETURA.md](docs/ARQUITETURA.md) para as decisões de design.

## Backup automático

A cada dia de uso o aplicativo gera um snapshot do banco em `%APPDATA%\SlinkyFinance\backups` (retenção de 7 cópias), usando a API de backup online do SQLite. Para restaurar: feche o aplicativo e copie um snapshot de volta para `%APPDATA%\SlinkyFinance\financas.db`.

## Capturas de tela

Capturas atuais geradas pela suíte `CapturaTests` (temas escuro e claro; conjunto completo em `docs/auditoria/imagens/`):

<p align="center">
  <img src="docs/auditoria/imagens/01-dashboard-escuro.png" width="820" alt="Início">
  <img src="docs/auditoria/imagens/02-transacoes-escuro.png" width="820" alt="Transações">
</p>
<p align="center">
  <img src="docs/auditoria/imagens/06-dialogo-nova-transacao-escuro.png" width="420" alt="Nova transação">
  <img src="docs/auditoria/imagens/08-dialogo-nova-meta-escuro.png" width="420" alt="Nova meta">
</p>
