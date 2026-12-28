# 00 — Sumário executivo (auditoria GLM independente)

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


**Projeto:** Slinky Finance 3.4.0 · **Commit auditado:** `722ceeb` (main) · **Data:** 12/11/2026
**Tipo:** auditoria independente **com execução** (build, suítes completas, CI analisado, sondagens locais)
**Código alterado:** nenhum · **Única alteração:** criação de `docs/auditorias/AUDITORIA_EXTERNA_GLM/`

## Números

| Item | Valor |
|---|---|
| Build Debug/Release | 0 erros, 0 warnings (ambos) |
| Testes executados | **136 unitários + 12 GUI — 148/148 aprovados localmente** |
| CI no runner GitHub | `dc4e9a0` verde · **`722ceeb` FALHOU** (1 teste GUI) · `4810844` em fila |
| Achados novos | **6**: 1 MEDIUM (CI vermelho em main) · 2 LOW · 3 INFO/MEDIUM |
| Achados anteriores revalidados | SF-001…029 + SF-030…051 — matriz em `18_PREVIOUS_AUDIT_COMPARISON.MD` |
| Dependências vulneráveis | 0 |

## Estado geral

Base sólida: arquitetura em camadas coerente, invariants financeiros I1-I3 cobertos por testes executados, WCAG AA verificado programaticamente, migrações compatíveis 2.x, segurança sem superfície de rede além do F6 (com verificação de hash). **O achado mais grave desta auditoria é de processo, não de produto**: o main está **vermelho no CI** — `DataTransacoesTests` não commita a data digitada no runner (sensível a foco/cultura; local passa). Correção de 1 linha recomendada no teste (ver `13_ISSUES_CATALOG.MD` SF-052).

## Principais riscos

1. **CI vermelho em main** (SF-052, MEDIUM, CONFIRMED por log) — bloqueia confiança no pipeline.
2. **SF-040 (herdado, HIGH)**: competência das movimentações de cartão/empréstimo fixada na data de criação — pendente de correção.
3. **SF-041 (herdado, MEDIUM)**: falha de instalação da atualização deixa o usuário sem app aberto.
4. **SF-053 (novo, MEDIUM)**: a auto-atualização usa sempre o instalador — usuários do **exe portátil** migram para Program Files e a cópia portátil fica obsoleta (decisão de produto necessária).
5. Integridade financeira: sem novas divergências — invariantes I1/I2/I3 executados e verdes.

## Conclusão

O projeto **está pronto para iniciar a etapa de correções**: os riscos remanescentes estão catalogados com evidência, plano e critérios. Nenhuma correção foi implementada nesta auditoria.
