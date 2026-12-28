# 01 — Inventário do projeto

**Commit:** `4810844` · 162 arquivos versionados · .NET 10 (WPF) · SQLite (Microsoft.Data.Sqlite 10.0.0 + SQLitePCLRaw bundle 3.0.5) · xUnit · Inno Setup (instalador) · GitHub Actions (CI)

## Estrutura

| Caminho | Finalidade |
|---|---|
| `src/SlinkyFinance/SlinkyFinance.csproj` | App WPF `net10.0-windows`; publish-only props fora do csproj (linha de comando) |
| `src/SlinkyFinance/Data/` | `Database` (conexão única, migrations, FTS5) + 5 repositórios |
| `src/SlinkyFinance/Services/` | Regras: Transacao, Carteira, Meta, CartaoCredito, Emprestimo, Backup, Atualizacao, ValorMonetario, Formatacao, exportadores |
| `src/SlinkyFinance/Views/` | MainWindow, 5 visões, 6 diálogos, `Linhas.cs`, `InteracaoLista.cs`, `MascaraValor.cs`, `Icones.cs`, `JanelaNativa.cs` |
| `src/SlinkyFinance/Themes/` | Paletas clara/escura, estilos, templates |
| `tests/SlinkyFinance.Tests/` | 136 execuções (9 classes) |
| `tests/SlinkyFinance.GuiTests/` | 12 execuções UIA (interação, captura, acessibilidade, campos de data) |
| `setup/SlinkyFinance.iss` | Instalador Inno (reabre o app também em instalação silenciosa) |
| `.github/workflows/ci.yml` | CI: build Release + suítes no `windows-latest` |
| `docs/auditorias/AUDITORIA_INTERNA/` | Auditorias anteriores (internas + externa) e `imagens/` |

## Artefatos locais NÃO versionados (presentes no disco, cobertos por `.gitignore`)

`financas.db`, `identifier.sqlite` (resquício Java — **candidato a exclusão local**), `dist/`, `installer/`, `target/` (resquício Maven — **candidato a exclusão local**), `app.iml` removido na rodada 1.

## Dependências (todas em uso)

`Microsoft.Data.Sqlite` + `SQLitePCLRaw.bundle_e_sqlite3` (3.0.5 — CVE do 2.1.11 evitado), `xunit`/`xunit.runner.visualstudio`, `FlaUI.UIA3` (GUI). Sem vulneráveis (`dotnet list package --vulnerable` vazio).

## Órfãos/duplicados

- **Nenhum arquivo versionado órfão** — varredura confirmou que todos os `.cs` compõem o app/testes e todos os `.png` de `Assets/icons/**` são referenciados por `Icones.cs` ou XAML.
- `docs/auditorias/AUDITORIA_EXTERNA_EXECUTAVEL/` (esta) vs `docs/auditorias/AUDITORIA_INTERNA/` (histórico): pastas distintas por propósito — manter.

## Observações

- Zero `TODO`/`FIXME` no código (grep).
- `.gitignore` cobre DBs, `bin/obj/dist`, segredos — sem binários versionados.
