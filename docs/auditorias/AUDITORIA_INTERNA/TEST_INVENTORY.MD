# Inventário de testes — Slinky Finance

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


Atualizado: 12/11/2026 (rodada 6) · Suítes: `tests/SlinkyFinance.Tests` (**136 execuções**) e `tests/SlinkyFinance.GuiTests` (**12 execuções**).

| Classe | Categoria | Métodos | Objetivo | Qualidade | Observações |
|---|---|---|---|---|---|
| `ValorMonetarioTests` | Unitário | 20 | Parsing/formatação monetária pt-BR (casos válidos, vazios, inválidos, inversão) | Boa | Cobertura de limites (`1,005`, `1.005`, `R$`) |
| `TransacaoServiceTests` | Integração/negócio | 15 | Registro, edição, exclusão, metas, saldo por carteira, rollback | Boa | Valida rollback real com banco (não mock) |
| `CarteiraServiceTests` | Integração/negócio | 7 | Saldos, transferências, validações de saldo inicial | Boa | — |
| `DatabaseTests` | Integração/persistência | 7 | Bootstrap, migration de banco legado 2.x, FTS5, filtros, transação aninhada | Boa | Migration testa schema Java real simulado |
| `PlanejamentoFinanceiroTests` | Unitário/integração | 15 | Cartão, empréstimos, metas (validações, totais, status de vencimento) | Boa | — |
| `ExporterTests` | Unitário | 4 | Formatos CSV (BOM, escapamento) e TXT (resumo) | Boa | — |
| `AuditoriaTests` | Auditoria (fases 3-6) | 14 | Busca degradada, Unicode, volumes (10k), concorrência, corrupção, idempotência | Boa | Criados nesta auditoria; incluem regressões de AUD-001/004 |
| `ManutencaoTests` | Auditoria (P6/P8) | 5 | Backup diário (criação, idempotência, poda) e rotação de log | Boa | Segunda rodada |
| `TestApp` | Suporte | — | Banco SQLite isolado por teste em `%TEMP%` | Adequada | Sem dados reais do usuário |
| `GuiTests` (projeto `SlinkyFinance.GuiTests`) | GUI/Interação (P1) | 6 | Automação UIA real: dashboard, navegação nas 5 visões, criação de transação persistida, Escape, diálogo de carteiras, tema com persistência | Boa | FlaUI 5; requer sessão interativa; roda no CI e com `--filter Category=GUI` |

## Testes que não existem

- Testes de carga além de 10k registros (suíte atual).
- Testes de acessibilidade automatizados (leitor de tela) — verificação via UIA parcialmente coberta pelos nomes acessíveis usados pela suíte GUI.
- Instalador automatizado no CI (script .iss versionado; ciclo instal/desinstal validado manualmente).

## Qualidade geral

Nenhum teste superficial detectado: todos usam assertions com valores concretos, banco real isolado (não mocks) e cobrem caminhos de erro. Um teste frágil foi corrigido durante a auditoria (asserção de CSV sensível a CRLF).
