# 05 — Auditoria de Desempenho

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD` e `docs/DECISOES_PRODUTO.MD`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** tempo de resposta percebido, custo de consultas, alocação, inicialização, renderização, backup e build/testes.
**Método:** inspeção de consultas SQL e do pipeline de renderização; referência cruzada com `docs/auditorias/AUDITORIA_INTERNA/PERFORMANCE_REPORT.MD` e com os testes de volume (`AuditoriaExternaTests.Volume_10MilTransacoes_ConsultasRapidas`).

---

## 1. Veredito

**Desempenho adequado ao propósito (app pessoal, milhares a dezenas de milhares de linhas).** Nenhum hotspot patológico; SQLite com índices corretos e WAL; FTS5 para texto livre. Os pontos de atenção são **consultas N+1 deliberadas** em cardinalidade pequena e **agregações em memória** que deveriam ser `SUM` no SQL — todos inócuos hoje, relevantes se o volume crescer 10×.

**Nota: 8/10.** Nota limitada apenas por medições formais inexistentes (não há benchmark contínuo) e pelos itens abaixo.

## 2. Linha de base medida nesta auditoria

| Operação | Medição |
|---|---|
| Build Release (3 projetos) | ~3 s |
| Suíte unitária (266 testes) | ~35 s |
| Suíte GUI (13 testes, Filtrada) | ~2 min |
| Teste de volume (10 mil transações) | presente e verde (`AuditoriaExternaTests`) |
| Publicação single-file (ReadyToRun) | documentado; não reexecutado aqui (semântica: extração de nativas no 1º start) |

Startup real (frio, single-file, 1ª execução extrai nativas para `%TEMP%\.net`) é o pior caso documentado pelo próprio projeto; execuções seguintes são ~instantâneas.

## 3. Constatações

### PERF-01 (Baixa) — N+1 em `CarteiraService.ListarResumos`
`ListarResumos()` faz `ListarCarteiras()` (1 query) + por carteira: `BuscarPorId` (1) + `CalcularSaldoPorCarteira` (1) + `CalcularTransferenciasEntrada/Saida` (2) = **1 + 4N queries** (para N=2 carteiras: 9). O dashboard chama isso a cada `Atualizar()`. Com 2–3 carteiras, desprezível (<1 ms cada); se carteiras se multiplicarem, vira gargalo linear. **Correção barata:** uma query agregada (`LEFT JOIN` + `GROUP BY`) ou aceitar como está e documentar.

### PERF-02 (Baixa) — Agregações em memória no repositório de cartão
`PagamentoCartaoRepository.CalcularTotalPagoEmParcelas` (`PagamentoCartaoRepository.cs:59-63`) carrega todos os pagamentos da compra para somar em LINQ. Trocar por `SELECT COALESCE(SUM(valor_centavos),0) ... WHERE compra_id=$c AND tipo='Parcela'`. Mesma classe: `ListarPorCompra(...).FirstOrDefault(Entrada)` para `BuscarEntrada` — aceitável (poucas linhas por compra), mas o SUM é o caso claro.

### PERF-03 (Baixa) — Listas sem paginação
`TransacoesView` carrega **todos** os resultados do filtro (`ListarPorFiltro`) na memória e materializa `List<LinhaTransacao>` completa. Com 50 mil lançamentos o filtro textual continua rápido (FTS), mas a materialização da UI e o `ItemsSource` crescem linearmente. O `ListBox` virtualiza visualmente, não na fonte. Recomendação futura: `TOP N` + "carregar mais", ou `ICollectionView` com paginação simples. Aceitável no volume atual (documentar o limite confortável: ~20 mil transações).

### PERF-04 (Info) — Dashboard recalcula tudo a cada navegação
Cada `Atualizar()` refaz: saldo total, receitas/despesas do mês, saldos por carteira, 10 recentes, metas, vencimentos (7 dias). São ~10 consultas leves; imperceptível. Não cachear sem necessidade (dados mudam a cada operação) — correto como está.

### PERF-05 (Info) — Backup diário
`BackupService.ExecutarBackupDiario` copia o banco inteiro via API online (consistente com WAL). Degradação linear com o tamanho do arquivo (tipicamente < 50 MB — desprezível). Retenção de 7 por `LastWriteTime`; se o relógio mudar, a poda pode errar — irrelevante na prática.

### PERF-06 (Info) — Tema e ícones
Troca de tema troca 1 dicionário de recursos — O(1) para os estilos estáticos. Ícones são decodificados uma vez e cacheados (`Icones.Cache`); tingimento por tema gera novas bitmaps por troca de tema, com cache por (arquivo, cor) — correto. `CarregarTintido` itera pixels em C#: ~10 ícones pequenos, custo único por sessão.

### PERF-07 (Info) — Conexão única e `busy_timeout`
Uma conexão compartilhada + `busy_timeout=5000` serializa escritas — correto para o modelo single-user; não há contenção real. GUI thread faz todo o I/O SQLite: com banco local, consultas são sub-milissegundo; não há bloqueio perceptível. Se o banco crescer para centenas de MB, reavaliar `async` no acesso a dados.

### PERF-08 (Info) — Exportadores
`TransacaoCsvExporter.Formatar` monta `StringBuilder` em memória e ordena com LINQ (`OrderBy`) — O(n log n) em memória; para o volume esperado, irrelevante. CSV escapa corretamente; sem streaming. Se algum dia exportar centenas de milhares de linhas, streamar para disco.

### PERF-09 (Info) — Build/CI
`dotnet build` incremental ~3 s; suíte completa < 3 min no runner Windows. ReadyToRun + single-file reduz startup; extração de nativas no 1º run é custo único por versão.

## 4. Índices vs. consultas (conferência cruzada)

| Consulta quente | Índice usado |
|---|---|
| `transacao` por `data DESC` (recentes, dashboard) | `idx_transacao_data_desc` |
| Receitas/despesas do mês (`tipo`, `data`) | `idx_transacao_tipo_data` |
| Filtro por categoria | `idx_transacao_categoria_data` |
| FTS `MATCH` | índice FTS5 interno |
| Compras por vencimento | `idx_compra_cartao_vencimento` |
| Parcelas por compra | `idx_cartao_pagamento_compra` |
| A pagar por vencimento | `idx_pagamento_pessoal_vencimento` |
| Meta por nome | `idx_meta_nome (NOCASE)` |

Sem `SCAN TABLE` nas consultas quentes — plano de consulta saudável para o volume.

## 5. Recomendações priorizadas

1. **[P3]** `SUM` em SQL em `CalcularTotalPagoEmParcelas` (PERF-02).
2. **[P3]** Uma query agregada para `ListarResumos` quando o número de carteiras crescer (PERF-01).
3. **[P3]** Registrar no README o limite confortável de dados (ex.: "testado até 10 mil transações; export completo carrega tudo em memória").
4. **[P4]** Benchmark automatizado opcional (`BenchmarkDotNet` ou o teste de volume existente) no CI para detectar regressão grosseira de consulta.
5. **[P4]** Se a base típica ultrapassar ~50 MB, medir `VACUUM` pós-migrações como passo de manutenção anual.

## 6. Conclusão

Nada no código atual ameaça a experiência do usuário em hardware comum, mesmo com anos de dados. As melhorias sugeridas são de higiene e preparo; nenhuma é bloqueante. A ausência de medição contínua (apenas o teste de volume pontual) é a principal lacuna — barata de fechar.
