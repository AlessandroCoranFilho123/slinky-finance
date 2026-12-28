# 16 — Handoff para o GLM

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


**O GLM deverá consultar os documentos desta auditoria (`docs/auditorias/AUDITORIA_EXTERNA_EXECUTAVEL/`) antes de alterar qualquer código. Deverá investigar o contexto de cada achado, corrigir os problemas individualmente ou em grupos tecnicamente relacionados, executar os testes correspondentes e verificar regressões. Não deverá assumir que a recomendação do auditor é necessariamente a única implementação possível.**

O GLM deverá preservar funcionalidades corretas e evitar refatorações não relacionadas aos achados.

## 1. O que é

Slinky Finance 3.4.0: app desktop Windows de finanças pessoais (C# 14 / WPF / .NET 10 / SQLite em `%APPDATA%\SlinkyFinance\financas.db`), reescrito da versão JavaFX 2.x com schema compatível. Distribuição: instalador Inno + exe portátil; CI no GitHub Actions; auto-atualização embutida (F6).

## 2. Estrutura

`Views (WPF) → Services (regras) → Data (SQLite)`; composição em `App.OnStartup` (classe `Servicos`); uma conexão SQLite; `Database.EmTransacao` reentrante; listas com view-models pré-formatados (`Views/Linhas.cs`); testes xUnit (unit `tests/SlinkyFinance.Tests`, UIA `tests/SlinkyFinance.GuiTests` com `xunit.runner.json` **serializado** — nunca paralelizar as fixtures de GUI).

## 3. Estado atual (commit `4810844`)

- **148 testes verdes** executados nesta auditoria (136 unit + 12 GUI) — baseline confiável.
- Contraste WCAG AA verificado programaticamente nos dois temas (`ContrasteTests`).
- Auditorias anteriores: rodadas 1-2 (internas, `docs/auditorias/AUDITORIA_INTERNA/`), rodada 3 (externa estática, `docs/auditorias/AUDITORIA_EXTERNA_ESTATICA/` + `TRIAGEM_EXTERNA.MD`), rodadas 4-5 (features F1-F6 + verificação visual).

## 4. Achados desta auditoria (13 — `12_ISSUES_CATALOG.MD`)

Prioridade: **SF-040** (competência das movimentações) → **SF-041** (falha de instalação) → **SF-042** (docs) → LOW/INFO conforme `13_REMEDIATION_ROADMAP.MD`.

## 5. Sequência de execução

1. Ler `00`, `12`, `13`, `14`, `15` desta pasta e `DECISOES_PRODUTO.MD` (em `docs/auditorias/AUDITORIA_INTERNA/`).
2. Baseline: `dotnet build SlinkyFinance.slnx` + `dotnet test` completo (expectativa: 136 + 12 verdes).
3. Corrigir por etapa do roadmap, com teste que falha → correção → verde → suíte completa.
4. Decisões de produto novas: registrar em `docs/DECISOES_PRODUTO.MD` antes de codificar.
5. Documentação por último (`11_DOCUMENTATION_AUDIT.MD`).

## 6. Cuidados especiais

- **Nunca** usar o `financas.db` real em testes — cópia em `%TEMP%` ou `SLINKYFINANCE_DB_PATH`.
- `EmTransacao` reentrante: manter atomicidade nas mudanças de F2 (estorno + inserção).
- Instâncias de `Meta`/`CompraCartaoCredito`/`Emprestimo` vindas da UI são **potencialmente obsoletas** — o banco é a fonte da verdade (padrão SF-004).
- Valores sempre `long` centavos; nada de `double`.
- Mudar `Themes/Templates.xaml` exige revalidar as capturas (`CapturaTests`) — partes `PART_*` do WPF são contratuais.
- GUI tests são **serializados** (`xunit.runner.json`) e precisam de sessão interativa.
- Requisições de rede existem (F6) — não adicionar outras sem decisão explícita.

## 7. Critérios de "concluído" por correção

(1) teste/roteiro que falhava agora passa; (2) suítes completas verdes; (3) linha correspondente preenchida em `17_MATRIZ_DE_RASTREABILIDADE.MD`; (4) nenhuma alteração fora do escopo do achado.
