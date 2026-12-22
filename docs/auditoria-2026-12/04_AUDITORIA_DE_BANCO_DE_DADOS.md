# 04 — Auditoria de Banco de Dados e Persistência

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** `src/SlinkyFinance/Data/*` (Database, 8 repositórios, RepositoryBase), schema, migrations, pragmas, FTS5, backups, integridade referencial e invariantes de dinheiro.
**Método:** leitura completa; inspeção do schema gerado (via `Initialize()` em `TestApp`); testes empíricos dedicados (ver §6).

---

## 1. Veredito

Esquema simples, adequado ao domínio, com **integridade transacional real** e busca textual bem resolvida (FTS5). Porém **a integridade referencial entre `transacao` e as tabelas de origem** (`compra_cartao_credito`, `emprestimo`, `cartao_pagamento`) **depende exclusivamente de código — e há um caminho de exclusão que a viola**, comprovado por teste nesta auditoria. Além disso, faltam constraints declarativas (`CHECK`, `NOT NULL` em FKs lógicas) e versionamento de schema formal.

**Nota: 6,5/10.** Nota derrubada pelos achados BD-01/BD-02 (integridade), não pela engenharia do restante.

## 2. Inventário do schema (gerado por `Database.Initialize`)

| Tabela | PK | Colunas-chave | Constraints |
|---|---|---|---|
| `meta` | `id TEXT` | `alvo_centavos` (nullable), `atual_centavos NOT NULL DEFAULT 0` | — |
| `carteira` | `id TEXT` | `nome UNIQUE NOT NULL`, `saldo_inicial_centavos NOT NULL DEFAULT 0` | UNIQUE(nome) |
| `transacao` | `id TEXT` | `valor_centavos NOT NULL`, `tipo`, `data`, `meta_id`, `categoria`, `carteira_id` | FK `meta_id → meta(id) ON DELETE SET NULL`; FK `carteira_id → carteira(id) ON DELETE SET NULL` |
| `compra_cartao_credito` | `id TEXT` | `parcelas`, `parcelas_pagas`, `valor_entrada_centavos`, `carteira_id`, `transacao_id` | **nenhuma FK** |
| `cartao_pagamento` | `id TEXT` | `compra_id`, `valor_centavos`, `transacao_id NOT NULL`, `tipo` | FK `compra_id → compra_cartao_credito(id) ON DELETE CASCADE`; **sem FK para `transacao`** |
| `emprestimo` | `id TEXT` | `transacao_id` | **nenhuma FK** |
| `pagamento_pessoal` | `id TEXT` | `proximo_vencimento`, `ativo` | — |
| `transferencia_carteira` | `id TEXT` | `origem/destino_carteira_id` | FK ambos `→ carteira(id) ON DELETE CASCADE` |
| `transacao_fts` | FTS5 external content | colunas `descricao, comentario, categoria, tipo, data`; `tokenize='unicode61 remove_diacritics 2'` | triggers `transacao_ai/ad/au` sincronizam |

Tipos monetários: sempre `INTEGER` de centavos — **correto**. Datas: `TEXT` ISO `yyyy-MM-dd` (ordenável, independente de cultura) — **correto**. IDs: `TEXT` com GUID "D" — estável e legível.

Índices: `data DESC`, `(tipo, data)`, `(categoria, data)`, `meta_id`, `carteira_id`, `nome COLLATE NOCASE` (meta/carteira), `vencimento`, `compra_id`, `proximo_vencimento`, `(tipo, data_pagamento)`, `(origem|destino, data)` — **cobertura adequada** ao padrão de consultas (filtros do dashboard e da tela de transações). Falta apenas índice em `transacao(rowid)` implícito (ok, rowid é o índice de tabelas rowid) e em `cartao_pagamento(transacao_id)` (ver BD-06).

Pragmas na conexão (`Database.ConfigurarConexao`): `foreign_keys=ON`, `busy_timeout=5000`, `journal_mode=WAL`, `synchronous=NORMAL`, `secure_delete=ON` — conjunto correto para app desktop mono-usuário.

## 3. Constatações

### BD-01 (Alta — confirmada em teste) — `transacao` órfã destrói o vínculo cartão/empréstimo
**Evidência (teste temporário executado nesta auditoria, removido após):**
1. `Cartao.Salvar(...)` + `PagarProximaParcela(...)` → `cartao_pagamento` contém (tipo `Parcela`, `transacao_id = X`);
2. `Transacoes.ExcluirTransacao(X)` (exatamente o que a tela de Transações faz) **tem sucesso**;
3. Resultado: `cartao_pagamento` mantém o registro com `transacao_id = X` inexistente; `parcelas_pagas` **não recua**; `CalcularTotalPagoEmParcelas` continua somando a parcela excluída → "Em aberto" subestima a dívida e o caixa registra a saída duas vezes (uma exclusão fantasma + pagamento intacto).

O mesmo para `emprestimo.transacao_id` (confirmado) e `compra_cartao_credito.transacao_id` (legado D-10). Não há `FOREIGN KEY` em nenhuma dessas colunas e nenhuma checagem em `TransacaoService.ExcluirTransacao`.

**Correção recomendada (defesa em profundidade):**
1. Serviço: em `ExcluirTransacao`, detectar vínculos (`cartao_pagamento.transacao_id`, `emprestimo.transacao_id`, `compra_cartao_credito.transacao_id`) e **bloquear com mensagem orientando** a excluir pelo fluxo de origem (ou estornar em cascata, se for a regra de produto).
2. Schema (próxima migration): FK `cartao_pagamento.transacao_id → transacao(id)` e `emprestimo.transacao_id → transacao(id)` (sem cascade — deve bloquear).
3. Transação única cobrindo exclusão + ajuste de `parcelas_pagas` (já há `EmTransacao`; basta usá-lo no caminho correto).

### BD-02 (Média — confirmada em teste) — `EmprestimoService.Salvar` com id inexistente cria movimentação órfã
`EmprestimoService.Salvar(idExistente?...)`: se `id` não existe, `MovimentacaoAnterior` devolve `null`, a movimentação é inserida e `repository.Atualizar(...)` afeta **0 linhas sem erro**. Resultado: transação criada sem empréstimo correspondente (confirmado: 1 transação criada, 0 empréstimos). Não há cenário de UI hoje (o diálogo sempre passa ids carregados do banco), mas é uma armadilha de API e corrompe o invariante silenciosamente. Correção: checar existência e `throw` (espelhar `CartaoCreditoService.AtualizarCompra`, que já faz `?? throw`), ou usar `ExecuteNonQuery()` retornando e validar `> 0`.

### BD-03 (Média) — Estorno de parcela por edição de "Parcelas já pagas" gera receita espúria e dessincroniza o rastreio
Ao reduzir `parcelas_pagas`, `AplicarVariacaoParcelas` insere `Transacao` de `Entrada` com `Categoria.Compras` (`CartaoCreditoService.cs:211-221`):
- **(a)** a entrada passa a contar em **"Receitas do mês"** do dashboard (filtro só exclui Adicionar/RetirarMeta — D-02), inflando a receita exibida;
- **(b)** nenhum registro em `cartao_pagamento` é criado/removido: `parcelas_pagas` cai, mas `TotalPago` não reflete;
- **(c)** a `Entrada` não é vinculada à compra (sem `transacao_id`), criando uma terceira fonte de verdade.
**Correção:** o estorno deve ser categoria neutra (ou `Outros` com flag), **ou** — melhor — não criar transação solta: remover/marcar o(s) `cartao_pagamento` correspondente(s) (estornando suas `transacao`s) mantendo uma única trilha. Decisão de produto, mas hoje o estado é inconsistente por construção.

### BD-04 (Baixa) — Sem `CHECK` constraints nem `NOT NULL` em colunas lógicas
`valor_centavos >= 0`, `parcelas >= 1`, `parcelas_pagas >= 0`, `tipo IN ('Entrada','Saida')`, `proximo_vencimento` não-nulo — tudo validado só na aplicação. Defesa em profundidade diria CHECK no schema. Como o SQLite suporta `CHECK` em tabelas criadas via migration, adicionar na próxima versão de schema é viável. Registrar como melhoria, não urgência (toda escrita passa pelos serviços, que validam).

### BD-05 (Baixa) — Ausência de versionamento formal de schema
As migrations são "adicione a coluna se faltar" (`AdicionarColunaSeFaltar`). Funciona para mudanças puramente aditivas; não há `user_version`, não há caminho para renomear/transformar dados, e uma falha de DDL no meio deixa o banco em estado parcialmente migrado (mitigado por `EmTransacao`, que torna DDL+DML atômicos — bom). **Recomendação:** adotar `PRAGMA user_version` com migrations sequenciais numeradas antes da próxima mudança estrutural (ex.: FKs novas do BD-01).

### BD-06 (Baixa) — `cartao_pagamento.transacao_id` sem índice
Sem FK e sem índice; usado em `ListarPorCompra`? Não — esse filtra por `compra_id` (indexado). Mas a consulta reversa "quais compras usam esta transação?" (necessária para corrigir BD-01) faria varredura completa. Criar índice junto com a FK.

### BD-07 (Info) — `CalcularTotalPagoEmParcelas` soma em memória
`PagamentoCartaoRepository.cs:59-63` carrega todas as parcelas para `.Where().Sum()`. Trivial no volume pessoal (centenas de linhas); ainda assim, `SELECT SUM(valor_centavos) ... WHERE tipo='Parcela'` é uma troca de 1 linha pela mesma semântica.

### BD-08 (Média — bug latente confirmado por sonda) — `Guid` cru como parâmetro em `CarteiraRepository`
`CalcularTransferenciasEntrada/Saida` passam o `Guid` **cru** (`CarteiraRepository.cs:55,62`), enquanto `InserirTransferencia` grava `.ToString()` **minúsculo**. Sonda executada nesta auditoria (`Microsoft.Data.Sqlite` grava um `Guid` nu como TEXT **maiúsculo**; `ToString()` produz minúsculas; comparação BINARY é case-sensitive): inserindo/consultando uma carteira com GUID contendo letras a–f, a consulta com parâmetro `Guid` retorna **0** e com `ToString()` retorna o valor correto. Hoje o defeito é **latente**: as únicas carteiras existentes (`00000000-…-0001/0002`) não contêm letras, então os saldos fecham — por isso os testes passam. No dia em que uma carteira com GUID hexadecimal for usada (ou a migração de dados ocorrer), transferências deixarão de ser contabilizadas silenciosamente na carteira de destino/origem (saldo inflado na origem, déficit no destino). Correção: `.ToString()` nos dois métodos (1 linha cada) + teste com carteira de GUID aleatório.

### BD-09 (Info) — Integridade de migration legada
`Initialize_MigraBancoLegadoSemColunasNovas` cobre o caminho Java→3.x (colunas `comentario/categoria/carteira_id` + backfill). **Não há teste para banco legado que já tenha `transacao` vazia vs. populada divergir**, nem para FTS criado sobre tabela com dados via `rebuild` — mas a lógica (`indiceCriadoAgora` → `INSERT ... 'rebuild'`) cobre o segundo caso e é exercitada na prática. Risco residual baixo.

## 4. Pontos fortes verificados

- **Atomicidade real** em todas as operações compostas (teste `AtualizacaoComposta_FalhaNaSegundaEtapa_RollbackTotal` e o rollback de `TransacaoService.Atualizar`).
- **FTS5 bem integrado**: triggers de sincronização `AFTER INSERT/DELETE/UPDATE`, índice externo (`content='transacao'`), rebuild automático na criação, busca com prefixo e sem acento testada (`DatabaseTests`).
- **Exclusão segura de metadados**: `secure_delete=ON` (minimiza resíduo de dados apagados), WAL para leituras concorrentes.
- **`EmTransacao` reentrante** com contador de profundidade — correto e testado.
- **Seed idempotente** das carteiras padrão (`INSERT OR IGNORE` com GUIDs fixos da versão Java) — compatibilidade histórica mantida por design.
- **Backup real** via API online do SQLite (`BackupService`), retenção 7, com poda tolerante a arquivo em uso.

## 5. Recomendações priorizadas

| # | Ação | Severidade que resolve | Esforço |
|---|------|--------|--------|
| P1 | Bloquear exclusão de transação vinculada (ou estornar em cascata) + FK `cartao_pagamento.transacao_id`, `emprestimo.transacao_id` → `transacao(id)` na próxima migration | BD-01 | Médio |
| P1 | `EmprestimoService.Salvar`: falhar quando `id` não existe | BD-02 | Trivial |
| P2 | Revisar o estorno por edição de "parcelas pagas" (categoria/rastreio) | BD-03 | Médio |
| P2 | Adotar `PRAGMA user_version` + migrations numeradas | BD-05 | Médio |
| P3 | `CHECK` constraints; índice em `cartao_pagamento(transacao_id)`; `SUM` em SQL | BD-04/06/07 | Baixo |
| P3 | Teste de restauração de backup (abrir o `.db` copiado e validar contagem) no CI | — | Baixo |

## 6. Conclusão

O desenho relacional é adequado e o uso do SQLite é correto (pragmas, WAL, FTS, transações). A única fragilidade estrutural é a **assimetria de integridade**: `meta_id` e `carteira_id` têm FK com ação declarada; os vínculos criados nas fases D-10/D-14/D-19 não têm — e o serviço de exclusão não os conhece. Corrigir BD-01/BD-02 é condição para chamar o módulo financeiro de "íntegro por construção".
