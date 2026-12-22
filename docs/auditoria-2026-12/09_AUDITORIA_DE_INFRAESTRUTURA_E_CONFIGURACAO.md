# 09 — Auditoria de Infraestrutura e Configuração

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** CI/CD (`.github/workflows`), build/publicação (`setup/`), empacotamento (Inno Setup), estrutura do repositório, arquivos soltos, higiene do working tree.
**Método:** inspeção dos arquivos; execução local do build Release e das suítes; `git status`; conferência de `.gitignore`.

---

## 1. Veredito

**Processo de release manual completo e funcional, mas sem nenhuma automação de qualidade além de compilar e rodar testes.** Não há lint, verificação de formato, scan de segredos, verificação de dependências nem publicação de cobertura. O instalador é sólido (Inno Setup, dados do usuário preservados, checagem de integridade pós-download). Higiene do repositório tem pendências concretas: **~315 MB de instaladores rastreados no git** (§4.1b), imagens modificadas não commitadas, banco real na raiz, ID de app inválido no instalador.

**Nota: 6,5/10.** Nota ancorada em: release robusta e CI com GUI real (+), lacunas de gate e higiene (−).

## 2. CI atual (`.github/workflows/ci.yml`)

Pipeline único, `windows-latest`, disparado em push/PR para `main`:

1. `actions/checkout@v4`
2. `setup-dotnet@v4` com `10.0.x`
3. `dotnet build SlinkyFinance.slnx -c Release`
4. `dotnet test tests/SlinkyFinance.Tests -c Release --no-build`
5. `dotnet test tests/SlinkyFinance.GuiTests -c Release --no-build --filter 'FullyQualifiedName!~Navegacao_Alcancar & FullyQualifiedName!~DataTransacoes'`
6. Dump de `erro.log` em `if: always()`

**O que está certo:** build+testes em Release; GUI tests no runner interativo (não stub); diagnóstico pós-falha; `fail-fast` implícito.
**O que falta:**

| Lacuna | Impacto |
|---|---|
| Sem cache de NuGet (`actions/cache` ou `cache: true` no setup-dotnet) | +30–60 s por run; trivial de corrigir |
| Sem verificação de formato/estilo (`dotnet format --verify-no-changes`) | divergência de estilo entra silenciosamente (ver COD-07) |
| Sem `dotnet list package --vulnerable` como gate | CVE nova em dependência passa despercebida |
| Sem coleta/publicação de cobertura | impossível ver regressão de cobertura (ver TEST-02) |
| Sem verificação de UTF-8/locale (embora exista teste equivalente em `ConsistenciaProjetoTests`) | parcialmente mitigado em código |
| Testes GUI com filtro por nome (`FullyQualifiedName!~`) | quebra silenciosa ao renomear o teste; usar `[Trait]` |
| Sem artifact de `.trx`/resultados publicados | diagnóstico pós-falha depende do log cru |
| Actions pinadas por major tag, não por SHA | ver DEP item 4 |

## 3. Publicação e release (`setup/Publicar.ps1` + `SlinkyFinance.iss`)

**Pontos fortes (incomuns para projeto solo):**
- Êxito exigido em cada etapa (`$ErrorActionPreference='Stop'`): branch = `main`, árvore limpa, bump sincronizado nos 3 arquivos (csproj/iss/manifest com regex específico — o bug do manifesto 3.4.5 virou guarda).
- Publicação `--self-contained -p:PublishSingleFile=true -p:PublishReadyToRun=true`.
- **Valida que o exe publicado inicia** (mata a release se o processo morre com código inesperado) — defesa real contra o bug SxS/manifesto.
- Hashes SHA-256 do exe e do instalador nas notas da release; verificação ponta a ponta (baixa o asset publicado e confere o hash) antes de declarar sucesso.
- Dados do usuário (`%APPDATA%\SlinkyFinance`) **preservados** na desinstalação (`[UninstallDelete]` vazio + comentário).

**Riscos/defeitos:**

| # | Item | Sev. |
|---|---|---|
| INFRA-01 | `AppId={{7E1B6C2A-9F4E-4C3B-8F2A-SMARTFINANCE31}` — não é um GUID válido ("SMARTFINANCE31" não é hex). Inno aceita (o AppId é opaco), mas **nunca poderá ser "corrigido" sem quebrar a cadeia de upgrade** (novo AppId = instalação paralela, atalhos duplicados). Decisão: manter e documentar; ou migrar conscientemente uma vez. | Baixa (risco de decisão, não de falha) |
| INFRA-02 | Token GitHub na linha de comando do `curl` (visível em lista de processos do usuário) | Baixa (ver SEG-06) |
| INFRA-03 | Release manual na máquina do autor: sem reprodutibilidade garantida (Inno Setup local, GCM local); sem SBOM | Baixa/Média |
| INFRA-04 | Instalador não assinado → SmartScreen no 1º uso (decisão U1 documentada) | Aceito |
| INFRA-05 | `$env:TEMP\sf-release-*.db` de validação é removido no `finally` — ok; mas `dist/` acumula artefatos antigos entre releases (crescimento de disco, sem limpeza) | Info |
| INFRA-06 | Nenhuma verificação de que a tag git == versão do csproj/iss (o script assume) | Info |

## 4. Repositório e higiene de arquivos

### 4.1 Estado da árvore de trabalho (no momento desta auditoria)

```
 M docs/auditoria/imagens/*.png   (21 arquivos — capturas regeneradas e NÃO commitadas)
?? (untracked) nenhum além dos ignorados
```

- **21 PNGs de documentação modificados e não commitados** — resultado do restyle D-21. Se não forem commitados, o `Publicar.ps1` (exige árvore limpa) trava; e o histórico documental fica incompleto. **Ação: commitar ou descartar conscientemente.**
- **`financas.db` (28 KB) na raiz do repositório** — banco SQLite **real** do usuário, não rastreado (`.gitignore: *.db`). Está protegido de commit acidental, mas é um arquivo de dados pessoais solto na árvore do projeto: qualquer `git add -f`, zip de pasta ou `git clean -fdx` o destruiria sem aviso. **Ação recomendada:** mover para `%APPDATA%\SlinkyFinance\` (local canônico) ou para fora do repo; apagar o `identifier.sqlite` (0 bytes, lixo de ferramenta).
- `.gitignore` cobre bin/obj/dist/outputs/IDE — correto para arquivos **novos**, mas **inócuo contra os 315 MB de instaladores já rastreados** (ver 4.1b). Incluir `*.db-shm`/`*.db-wal` está coberto por `*.db-*`.

### 4.1b Instaladores de 47 MB rastreados no git (achado desta auditoria, grave)

Apesar de `.gitignore` listar `setup/Output/`, **sete instaladores estão versionados**:
`setup/Output/SlinkyFinance-Setup-3.1.0.exe` … `3.4.2.exe` — **~315 MB no histórico do repositório** (`git ls-tree -r -l HEAD -- setup/Output`). Clones baixam centenas de MB à toa; binários de release não pertencem a VCS (pertencem às Releases do GitHub). Risco adicional: os `.exe` antigos contêm builds com defeitos já corrigidos. **Ação:** `git rm -r --cached setup/Output` + `git filter-repo` (ou BFG) para purgar o histórico, e release dos binários apenas via GitHub Releases.

### 4.2 Histórico e estrutura

- 104 commits em ~12 meses; mensagens em pt-BR, descritivas; convenção de prefixo (`Restyle:`, `Sidebar:`) consistente o suficiente.
- `.slnx` (formato XML novo) com 3 projetos — `dotnet sln` não o manipula bem (documentado pelo autor); ok.
- Sem `GitHub Actions` de release — release é manual por design (documentado no README).
- Sem tags anotadas recentes verificáveis sem `git tag` (não inspecionado em profundidade — fora do necessário).

## 5. Configurações de build

| Item | Estado | Avaliação |
|---|---|---|
| `Nullable=enable`, `ImplicitUsings` | sim | bom |
| `TreatWarningsAsErrors` | **não** | recomendável `true` para `Release` |
| `.editorconfig` / analyzers | **ausente** | ver COD-07 |
| `Version` em 3 lugares (csproj/iss/manifest) | sincronizado por teste + script | frgil porém guardado por teste (`Versao_DoCsproj_CasaComOInstalador`) — manter |
| `PublishSingleFile` fora do csproj | deliberado (comentado) | correto — documentado |
| `SatelliteResourceLanguages=en` | ok | reduz satélites |
| Símbolos de debug em Release | padrão (pdbonly) | aceitável para app pessoal |

## 6. Recomendações priorizadas

1. **[P1]** Commitar (ou descartar) os 21 PNGs; mover `financas.db` para fora do repo; remover `identifier.sqlite`.
2. **[P2]** CI: cache de NuGet, `--vulnerable` como gate, `dotnet format --verify-no-changes`, coleta de cobertura; trocar filtro por `[Trait]`.
3. **[P2]** Expurgar `setup/Output/*.exe` do histórico git (`git rm -r --cached` + filter-repo/BFG) e passar a publicar instaladores somente como assets de Release (§4.1b).
4. **[P2]** `TreatWarningsAsErrors` em Release + `.editorconfig`.
5. **[P3]** Release: gerar SBOM (`dotnet list package --include-transitive > sbom.txt` anexado à release) e checksums já existentes; considerar GitHub Actions para o passo de verificação (não para assinatura).
6. **[P3]** `INFRA-01`: documentar o AppId como imutável no `SlinkyFinance.iss` (comentário) para ninguém "consertar" depois.
7. **[P3]** Documentar matriz de testes de release no README (o que roda manualmente antes de cada release).

## 7. Conclusão

A infraestrutura reflete um projeto de um mantenedor com forte disciplina manual (checagens, hashes, guarda de versão) e **nenhuma automação de política**. O gap entre "processo manual robusto" e "processo garantido por máquina" é exatamente onde este projeto ainda perde — fechá-lo custaria horas, não dias.
