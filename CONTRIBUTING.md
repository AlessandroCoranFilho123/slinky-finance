# Contribuindo

## Requisitos

- Windows 10/11 (para a UI WPF de referência e a suíte GUI UIA) ou Linux (para Core/Avalonia)
- [.NET SDK 10 ou superior](https://dotnet.microsoft.com/download)
- Inno Setup 6 (somente para gerar o instalador WPF)

## Build e testes

```bash
# solução completa (Windows: Core + Avalonia + WPF + testes)
dotnet build SlinkyFinance.slnx -c Release

# suítes portáveis (net10.0, rodam em Windows e Linux)
dotnet test tests/SlinkyFinance.Tests
dotnet test tests/SlinkyFinance.Avalonia.Tests
```

A suíte de interface WPF (`tests/SlinkyFinance.GuiTests`) exige uma sessão interativa
do Windows desbloqueada e roda com UIA/FlaUI:

```bash
dotnet test tests/SlinkyFinance.GuiTests --filter "Category!=GuiExcluidoCI"
```

## Padrões do código

- Nomes de domínio em português (classes, métodos e variáveis), como no restante do projeto.
- Core (`src/SlinkyFinance.Core`) é `net10.0` puro: sem WPF, WinForms, Win32 ou Registry.
  Regras de negócio, persistência, paleta, caminhos e exportadores ficam no Core e são
  consumidos pelas duas UIs (WPF de referência e Avalonia).
- Sem framework MVVM e sem dependências pesadas; code-behind e linhas de apresentação
  seguem o padrão existente nas duas UIs.
- Estilos visuais usam os tokens definidos em `src/SlinkyFinance/Themes/` (WPF) e em
  `src/SlinkyFinance.Avalonia/App.axaml` (Avalonia) (D-21): não introduza
  `CornerRadius`/`FontSize`/`FontFamily` literais em `.xaml`/`.axaml`.
- Ligação à UI Avalonia: `AvaloniaUseCompiledBindingsByDefault=false` e `AVLN3001`
  suprimido — decisão registrada em `docs/MIGRACAO_AVALONIA.md`.
- Toda correção de bug deve vir com um teste que a cubra (o mapa está em `docs/REGRESSAO.md`).
- Arquivos de código são UTF-8 estrito.

## Commits

- Mensagens no imperativo, no padrão usado no histórico: `feat:`, `fix:`, `docs:`, `refactor:`, `style:`, `perf:`, `chore:`.
- Commits e push seguem o `AGENTS.md`: commit livre; push somente com autorização do mantenedor.

## Publicação

O fluxo completo WPF (bump de versão, testes, instalador, release e verificação) está em
`setup/Publicar.ps1` e documentado em `docs/ARQUITETURA.md`. A variante Avalonia publica
com `dotnet publish src/SlinkyFinance.Avalonia -c Release -r win-x64 --self-contained false`
e `-r linux-x64`; o empacotamento e a atualização automática Linux ainda estão pendentes
(ver `docs/MIGRACAO_AVALONIA.md`).
