# 14 — Plano de testes pós-correção

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


Convenções: `TestApp` (banco isolado), centavos, `DateOnly` fixo quando determinístico. Executar com `dotnet test` completo + `CapturaTests` para evidências visuais.

## Novos testes (a implementar pelo GLM junto às correções)

| ID | Objetivo | Pré-condição | Passos | Esperado | Critério |
|---|---|---|---|---|---|
| NT-1 | Movimentação usa a competência definida | correção SF-040 aplicada | criar compra com competência 15/01/2026 | `movimentacao.Data == 15/01/2026` | passa |
| NT-2 | Migração 2.x de compra/emprestimo | banco legado com as tabelas antigas | `Initialize` | 3 colunas adicionadas; registros preservados | passa |
| NT-3 | Editar compra preserva a competência | compra de 15/01 editada hoje | `Salvar` com mesmo id | `movimentacao.Data == 15/01/2026` | passa |
| NT-4 | `VerificarNovaVersaoAsync` com HTTP abstraído | cliente falso (versão nova/igual/erro 500) | chamar 3× | informa / null / null | passa |
| NT-5 | Vínculo `transacao_id` órfão na edição | manipular banco apagando a transação | editar compra | 1 movimentação no total (sem duplicar) | passa |
| NT-6 | Janela de download possui Owner e cancelamento | correção SF-046 aplicada | abrir e cancelar | janela fecha; sem download parcial em uso | manual/UIA |

## Regressão obrigatória (existente)

- Toda a suíte unitária (136) — em especial T-004*, T-005*, T-006*, T-007, T-008, T-011, TR_*.
- `GuiTests` (12) — interação, acessibilidade, campos de data.
- `CapturaTests` — evidências visuais nos dois temas (comparação contra `docs/imagens/`).

## Critérios de aprovação

Nenhuma falha; reconciliação I1/I2/I3 mantidas; capturas novas sem regressão visual de contraste (ContrasteTests + leitura das imagens).
