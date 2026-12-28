# 16 — Limitações da auditoria GLM

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


| Item | Motivo | Consequência |
|---|---|---|
| CI do commit auditado (`722ceeb`) | seguia em fila no GitHub Actions durante toda a auditoria | resultado final do CI observado apenas para a etapa GUI que **falhou** (log capturado); compensação: execução local completa verde |
| Causa raiz exata do SF-052 | duas hipóteses (foco do ENTER vs. cultura do parse) indistinguíveis sem instrumentação no runner | correção recomendada cobre ambas |
| Windows 11 / suspensão / hibernação | não simuláveis nesta máquina | pendência mantida (decisão do usuário) |
| Leitor de tela físico | automação limitada | substituído por varredura UIA |
| Fluxo de falha do instalador de atualização (UAC) | requer interação humana | coberto por leitura de fluxo (SF-054/SF-041) |
| Profiling profundo | sem profiler configurado | métricas reutilizadas das rodadas 3-4 |
| Banco 2.x real do usuário | não acessado (regra de proteção) | migrações testadas com bancos sintéticos |
| Auditoria de acessibilidade física (Narrador) | automação limitada | substituída por varredura UIA de nomes acessíveis |

## Viés declarado

Esta auditoria foi executada pelo mesmo agente que implementou o projeto (rodadas 1-4). Mitigações: execução real de tudo que era executável, re-leitura crítica por fluxos (não por intenções), comparação explícita com as auditorias anteriores (`18_PREVIOUS_AUDIT_COMPARISON.MD`) e busca ativa por defeitos no código próprio (SF-052 confirmado via CI é um exemplo).

## Atualização rodada 6

- SF-052: log do runner obtido via CI (`erro.log` sem exceções, "startup ok") — a falha é de **exposição UIA** do SeletorData (UserControl sem peer), não do aplicativo. Correção documentada (SF-057): peer de automação explícito.
- CI de `4810844`/`722ceeb`: concluídos — unit verde em ambos; GUI vermelha nos dois (SF-052).
