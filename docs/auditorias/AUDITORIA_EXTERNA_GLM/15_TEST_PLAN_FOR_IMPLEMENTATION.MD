# 15 — Plano de testes para implementação (GLM)

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


Regressão mínima após CADA correção: `dotnet test tests/SlinkyFinance.Tests` (136) + `dotnet test tests/SlinkyFinance.GuiTests -c Release` (12, serializado).

## Testes novos por correção

| Correção | Teste | Critério de aceite |
|---|---|---|
| SF-040 | NT-1/NT-3 (competência preservada no banco) | movimentação.Data = competência; T-R conserva |
| SF-041 | Roteiro manual: recusar UAC com banco isolado; log contém o evento | app reaberto OU mensagem específica |
| SF-052 | O próprio `DataTransacoesTests` no CI | 2 execuções CI consecutivas verdes |
| SF-053 | Decisão de distribuição documentada; se in-place: teste de substituição agendada | comportamento conforme decisão |
| SF-055 | UIA: janela de download possui Owner e fecha ao cancelar | manual/UIA |
| SF-056 | Verificar pasta `%TEMP%\SlinkyFinance-Update` após download | contém apenas o instalador atual |
| F6/NT-4 | `VerificarNovaVersaoAsync` com HTTP abstraído | nova→informa; igual→null; erro→null |
| F2 (regressão financeira) | T-R + F2_* | conservação de dinheiro em todos os cenários |

## Verificação visual

`CapturaTests` (2 testes) após qualquer mudança em `Themes/*` ou `Views/*` — comparar contra `docs/imagens/` (regressão de contraste/progresso/cards).
