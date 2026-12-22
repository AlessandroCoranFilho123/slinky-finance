# Contribuindo

## Requisitos

- Windows 10/11
- [.NET SDK 10 ou superior](https://dotnet.microsoft.com/download)
- Inno Setup 6 (somente para gerar o instalador)

## Build e testes

```bash
dotnet build SlinkyFinance.slnx -c Release
dotnet test tests/SlinkyFinance.Tests
```

A suíte de interface (`tests/SlinkyFinance.GuiTests`) exige uma sessão interativa
do Windows desbloqueada e roda com UIA/FlaUI:

```bash
dotnet test tests/SlinkyFinance.GuiTests --filter "Category!=GuiExcluidoCI"
```

## Padrões do código

- Nomes de domínio em português (classes, métodos e variáveis), como no restante do projeto.
- WPF puro: sem framework MVVM e sem dependências pesadas.
- Estilos visuais usam os tokens definidos em `src/SlinkyFinance/Themes/` (D-21): não
  introduza `CornerRadius`/`FontSize` literais em XAML.
- Toda correção de bug deve vir com um teste que a cubra (o mapa está em `docs/REGRESSAO.md`).
- Arquivos de código são UTF-8 estrito.

## Commits

- Mensagens no imperativo, no padrão usado no histórico: `feat:`, `fix:`, `docs:`, `refactor:`, `style:`, `perf:`, `chore:`.
- Commits e push seguem o `AGENTS.md`: commit livre; push somente com autorização do mantenedor.

## Publicação

O fluxo completo (bump de versão, testes, instalador, release e verificação) está em
`setup/Publicar.ps1` e documentado em `docs/ARQUITETURA.md`.
