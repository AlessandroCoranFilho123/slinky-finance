# 08 — Auditoria de Dependências e Supply Chain

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** pacotes NuGet diretos e transitivos, runtime .NET, toolchain de build e publicação, licenças.
**Método:** `dotnet list package --vulnerable --include-transitive`, `dotnet list package --outdated`, inspeção dos `.csproj`, `setup/*` e CI.

---

## 1. Veredito

**Superfície mínima e saudável.** Apenas **2 dependências de runtime** em produção (SQLite), todas dentro do suporte do .NET 10 LTS, **zero vulnerabilidades conhecidas**, versões fixadas exatamente (sem ranges flutuantes). Riscos residuais: patches desatualizados nos pacotes de teste, ausência de lock file e de automação de atualização (Dependabot), e cadeia de publicação (instalação + atualização) que depende de confiança no GitHub (documentado em 03-SEGURANÇA).

**Nota: 8,5/10.** Nota ancorada em: zero CVE (+), minimalidade (+), ausência de lock file/automação e patches pendentes (−).

## 2. Inventário completo

### Produção (`src/SlinkyFinance`)

| Pacote | Versão | Papel | Licença (conhecimento geral) | Estado |
|---|---|---|---|---|
| `Microsoft.Data.Sqlite` | 10.0.0 | Acesso ADO.NET ao SQLite | MIT | Atual major; **11.0.1 disponível** |
| `SQLitePCLRaw.bundle_e_sqlite3` | 3.0.5 | Nativo SQLite (e_sqlite3) | Apache-2.0 | Atual (corrige CVE do bundle 2.x) |

- O fix explícito do bundle (comentário no `.csproj`) mostra atenção a CVE transitivo — positivo.
- Êxito `NativeSQLite3`/`e_sqlite3` via bundle: correto para self-contained single-file.

### Testes (`tests/SlinkyFinance.Tests`, `tests/SlinkyFinance.GuiTests`)

| Pacote | Versão | Mais recente | Papel |
|---|---|---|---|
| `Microsoft.NET.Test.Sdk` | 18.0.0 | 18.13.0 | runner |
| `xunit` | 2.9.3 | 2.9.3 (estável) | asserts |
| `xunit.runner.visualstudio` | 3.1.5 | 4.0.2 | integração IDE/CI |
| `FlaUI.UIA3` | 5.0.0 | 5.x | automação UIA (GUI tests) |

### Runtime e toolchain

| Item | Versão/Estado |
|---|---|
| Target framework | `net10.0-windows` (Windows-only por design) |
| SDK exigido | .NET SDK 10 (CI usa `10.0.x` via `actions/setup-dotnet@v4`) |
| SDK local do autor | 11.0.101 (preview/STS) + 10.0.301/401 instalados |
| `LangVersion` | padrão do SDK (C# 14) |
| Dependências de SO | WPF (in-box), `dwmapi.dll`/`user32.dll` (P/Invoke, tolerante a ausência) |

## 3. Vulnerabilidades conhecidas

`dotnet list package --vulnerable --include-transitive` → **nenhuma** (executado em 2026-12-11, fontes nuget.org). O histórico do projeto confirma atenção a este ponto (correção do bundle 2.1.11 → 3.0.5 por CVE; remoção de `NoWarn` — SF-027).

**Não coberto por essa consulta:** vulnerabilidades em ações do GitHub (`actions/checkout@v4`, `actions/setup-dotnet@v4` — pinadas por major tag, não por SHA) e no instalador Inno Setup 6 (ferramenta local, fora do NuGet). Ambos os riscos são de supply chain indireta; recomendação na seção 5.

## 4. Constatações

### DEP-01 (Baixa) — Patches de teste desatualizados
`Microsoft.NET.Test.Sdk` 18.0.0 → 18.13.0; `xunit.runner.visualstudio` 3.1.5 → 4.0.2 (major — ler guia de migração antes). Sem impacto em produção; atualizar em janela de manutenção.

### DEP-02 (Baixa) — `Microsoft.Data.Sqlite` 11.0.1 disponível
Atualização major do provider junto com o runtime 11 (STS). Como o TFM é `net10.0-windows`, permanecer no 10.0.x é **correto** até a migração do TFM; não pular major isoladamente.

### DEP-03 (Média) — Sem lock file (`packages.lock.json`) nem `RestoreLockedMode`
Versões exatas nos `.csproj` mitigam deriva, mas restaurações transitivas não são travadas/verificadas em CI. Habilitar `<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>` + `packages.lock.json` commitado + `RestoreLockedMode=true` no CI elimina subidas silenciosas de transitivos.

### DEP-04 (Média) — Sem automação de atualização (Dependabot/Renovate)
Nenhuma configuração em `.github/`. Um `dependabot.yml` semanal agrupando `test-tools` eliminaria a defasagem silenciosa (hoje: 4 pacotes desatualizados).

### DEP-05 (Info) — Licenças e compatibilidade
Todas as dependências têm licenças permissivas compatíveis com o uso (MIT/Apache-2.0) — app pessoal e redistribuível. Nenhuma dependência copyleft. Recomenda-se verificação automatizada (ex.: `dotnet-project-licenses` ou passo no CI) para manter isso verdadeiro ao longo do tempo.

### DEP-06 (Info) — TFM travado em Windows é intencional
`net10.0-windows` + WPF impedem build/execução fora do Windows; coberto pelo CI (`windows-latest`). Nenhuma dependência portátil é forçada. Documentar para contribuidores Linux/macOS.

### DEP-07 (Info) — Cadeia de publicação fora do .NET
- Inno Setup 6 (gratuito) — ferramenta externa não versionada no repo; versão não travada (`ISCC` encontrado em `%LOCALAPPDATA%\Programs\Inno Setup 6`).
- `curl.exe` usado pelo `Publicar.ps1` para chamar a API GitHub — presente no Windows 10+ (bom); comportamento depende do PATH do ambiente de release.
- `git credential fill` como fonte do token — adequado, mas ver SEG-06 (token na linha de comando).

## 5. Recomendações priorizadas

| # | Ação | Esforço |
|---|------|--------|
| 1 | `packages.lock.json` + `RestoreLockedMode` no CI | 30 min |
| 2 | `.github/dependabot.yml` (nuget, weekly, grupo dev-deps) | 15 min |
| 3 | Atualizar Test.Sdk 18.0.0→18.13.0 e runner.visualstudio → 3.2.x (avaliar 4.x) | 30 min + testes |
| 4 | Pin de ações GitHub por SHA (`actions/checkout@<sha>`) no CI | 15 min |
| 5 | Verificação de licença no CI (regra simples: falhar em licenças não-MIT/Apache/BSD) | 1 h |
| 6 | Registrar versão mínima do Inno Setup no README/release notes | 5 min |

## 6. Conclusão

Dependency hygiene é um ponto forte do projeto: minimalista, sem vulnerabilidades conhecidas, com histórico de resposta a CVE. As lacunas são de **processo** (lock file, automação, pinning de ações), não de conteúdo — todas baratas de fechar.
