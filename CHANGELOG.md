# Changelog

O histórico completo, com notas de cada versão e os hashes dos instaladores, está em
[Releases](https://github.com/AlessandroCoranFilho123/slinky-finance/releases).
Este arquivo resume as mudanças mais recentes.

## [3.8.0] - 2026-12-27

### Adicionado

- Variante Avalonia (`src/SlinkyFinance.Avalonia`, `net10.0`) para Windows e Linux (Linux em preparação), compartilhando `SlinkyFinance.Core` com o WPF: dashboard, transações, cartão, carteiras, metas, empréstimos, planejamento, configurações e exportação, com temas claro/escuro e ícones tingidos via SkiaSharp.
- Testes headless Avalonia (`tests/SlinkyFinance.Avalonia.Tests`), publicação CI `win-x64`/`linux-x64` e job `ubuntu-latest`.

### Alterado

- WPF passa a consumir o `SlinkyFinance.Core` (código de domínio, dados e serviços compartilhado com o Avalonia).
- Paletas: hover mais visível no tema claro (`BrushHover`) e hover suave para ações de perigo (`BrushSaidaSuave`).
- Documentação reorganizada em `docs/auditorias/`, arquivos `.MD` em UPPERCASE e documentos vivos `docs/DECISOES_PRODUTO.MD` e `docs/PENDENCIAS.MD`.

### Corrigido

- Avalonia: execução sem janela de console, diálogos sem barra do sistema operacional com cartões arredondados, calendário compacto no lugar do `DatePicker`, cor do texto das opções do ComboBox estável, área completa de clique no calendário/listas/opções e estados vazios das listas.

## [3.7.0] - 2026-12-22

### Alterado

- Rebrand completo: Smart Finance passa a se chamar **Slinky Finance** (aplicativo, executável, instalador, site e documentação).
- Os dados de `%APPDATA%\SmartFinance` são copiados automaticamente para `%APPDATA%\SlinkyFinance` na primeira execução; a pasta antiga é preservada.
- Metadados do executável passam a exibir "Slinky Finance" no Gerenciador de Tarefas.

## [3.6.0] - 2026-12-10

### Alterado

- Novo tema escuro (grafite) com paleta, raios e tipografia tokenizados (D-21).
- Ícones dos diálogos brancos no tema escuro; sidebar empilhada e centralizada.
