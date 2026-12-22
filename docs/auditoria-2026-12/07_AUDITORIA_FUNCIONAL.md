# 07 — Auditoria Funcional

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** todas as funcionalidades oferecidas ao usuário (README 3.6.0), fluxo a fluxo, contra o código e contra execução real da suíte.
**Método:** exercício de cada fluxo no código + testes existentes + 3 cenários empíricos adicionais (órfãos) executados nesta auditoria.

Legenda de status: **OK** = implementado e verificado · **OK*\*** = implementado com ressalva · **FALHOU** = defeito confirmado.

---

## 1. Veredito

O conjunto de funcionalidades prometido no README **está, na essência, entregue e funcional** — os fluxos de dinheiro centrais (transações, carteiras, metas, cartão com entrada/amortização, empréstimos, compromissos "A pagar") funcionam e são protegidos por testes. **Três defeitos de integridade foram confirmados empiricamente** (exclusão de transação vinculada; empréstimo com id inexistente; estorno de parcela com categoria inflando receitas). Nenhum impede o uso diário; todos corrompem silenciosamente os números exibidos.

**Nota: 7,0/10.** Nota ancorada em FUNC-01 (integridade) e FUNC-03 (relatórios).

## 2. Matriz funcional × evidência

| # | Funcionalidade | Status | Evidência |
|---|---|---|---|
| F-01 | Transações entrada/saída com categorias, comentário, data, carteira | OK | `TransacaoServiceTests` (16), `TransacoesView` |
| F-02 | Validação de saldo na saída (D-04) | OK | `RegistrarSaida_SemSaldo_LancaEGravaNada`, `Atualizar_ComValidacaoFalha_FazRollbackCompleto` |
| F-03 | Editar transação preservando id e competência | OK | `Atualizar_PreservaIdOriginal`, rollback testado |
| F-04 | Excluir transação reverte meta | OK | `ExcluirTransacao_DeAplicacaoMeta_ReverteSaldoDaMeta` |
| F-05 | **Excluir transação vinculada a cartão/empréstimo** | **FALHOU** | FUNC-01 (confirmado por teste nesta auditoria) |
| F-06 | Busca textual com prefixo, sem acento (FTS5) | OK | `DatabaseTests.BuscaTextual_*`; `AuditoriaTests.Busca_*` |
| F-07 | Filtros tipo/categoria/período combináveis | OK | `FiltroCombinado_AplicaTipoCategoriaEPeriodo` |
| F-08 | Exportar CSV (BOM, `;`, escape formula) | OK | `ExporterTests` (5 testes) |
| F-09 | Exportar TXT com resumo | OK | idem |
| F-10 | Carteiras Banco/Dinheiro; saldos; transferências com validação | OK | `CarteiraServiceTests` (6) |
| F-11 | Saldo inicial editável com piso no saldo atual | OK | `AtualizarSaldoInicial_*` |
| F-12 | Metas: criar/editar/excluir com proteção de valor acumulado (D-01) | OK | `PlanejamentoFinanceiroTests` (Metas_*); `MetaService.DeletarMeta` |
| F-13 | Aplicar/resgatar meta com clamp ao restante/acumulado | OK | `RegistrarAplicarMeta_*`, `RegistrarResgateMeta_*` |
| F-14 | Metas: exclusão desvincula transações (FK SET NULL) | OK | verificado no schema + `Metas_Excluir_SemValorAcumulado_RevinculaTransacoesParaNulo` |
| F-15 | Cartão: acordo entrada × parcelas, última parcela absorve resíduo | OK | `CartaoAcordoTests` (16), `ValorParcela_*` |
| F-16 | Pagar parcela com saldo validado; amortização com desconto | OK | `PagarProximaParcela_*`, `Amortizacao_*` |
| F-17 | Legado D-10 (transacao_id) preservado; pagar parcela bloqueado | OK | `Legado_*` |
| F-18 | Edição de "parcelas já pagas" gera/estorna diferença | OK* | `F2_EditarCompra_VariacaoDePagas_GeraMovimentoDaDiferenca` — **mas** o estorno gera Entrada "Compras" (FUNC-03) |
| F-19 | Empréstimos (Emprestei/Pedi) com movimentação vinculada | OK* | `F2_Emprestei_GeraSaidaNaCarteira` etc. — saída de "Emprestei" **sem** validação de saldo é exceção deliberada D-15 |
| F-20 | "A pagar" recorrente com marcar-como-pago (avança 1 mês) | OK | `PagamentoPessoalTests` (12) |
| F-21 | Banner "Próximos pagamentos" (7 dias, cartão + A pagar) | OK | `APagarView`, `DashboardView.AtualizarVencimentos`; cores por urgência |
| F-22 | Dashboard (saldo total, receitas/despesas do mês, recentes) | OK | `DashboardView`; totais excluem meta-moves (D-02) |
| F-23 | Temas claro/escuro com persistência | OK | `TemaManager`; `CapturaTests` (pixels); `AlinhamentoTests` |
| F-24 | Backup diário automático (7 cópias) | OK | `ManutencaoTests`; `BackupService` |
| F-25 | Auto-atualização (1×/dia, hash SHA-256, recusa sem hash) | OK* | código + `F5/F6_*`; instalação real não exercitada em CI |
| F-26 | Instância única (mutex) | OK | `App.OnStartup`; diálogo para 2ª instância |
| F-27 | Migração de banco Java 2.x | OK | `Initialize_MigraBancoLegadoSemColunasNovas` |
| F-28 | Exclusão de empréstimo/cartão estorna movimentações | OK | `Deletar` em ambos os serviços; `F2_ExcluirEmprestimo_EstornaMovimentacao` |
| F-29 | Onboarding/primeiro uso | **Ausente** | Nenhuma tela ou texto guia o primeiro uso (meta, saldo inicial). Primeiro contato = dashboard zerado + tela de transações |
| F-30 | Desfazer (undo) | Ausente | Exclusões são definitivas (com confirmação). Aceitável no contexto |
| F-31 | Relatórios/gráficos (além de barras de progresso) | Ausente | Fora do escopo atual; README não promete |
| F-32 | Importação (OFX/CSV) | Ausente | Não prometido; lacuna competitiva óbvia para evolução |

## 3. Constatações detalhadas

### FUNC-01 (Alta — confirmada em execução) — Excluir transação pela tela órfã a origem
**Cenário:** criar acordo de cartão com parcela paga → abrir **Transações** → localizar "Parcela: …" → excluir.
**Resultado observado:** a transação some; `cartao_pagamento.parcelas` continua "paga"; `parcelas_pagas` não recua; "Total pago" e "Em aberto" ficam errados para sempre. Análogo para empréstimo (movimentação deletada, `emprestimo.transacao_id` pendurado).
**Raiz:** `TransacaoService.ExcluirTransacao` só conhece o domínio de *metas*; não conhece vínculos de cartão/empréstimo. A UI não avisa.
**Impacto:** corrupção silenciosa e irreversível dos números que o usuário usa para decidir.
**Correção (uma das):** (a) bloquear exclusão quando há vínculo, com mensagem "exclua pela tela de Cartão/Empréstimos"; ou (b) estornar em cascata (estorno como nova transação + baixa de `parcelas_pagas`). (a) é mais segura e barata.

### FUNC-02 (Média — confirmada em execução) — `EmprestimoService.Salvar` com id inexistente
Cria a movimentação e não grava o empréstimo (UPDATE 0 linhas, sem erro). Inalcançável pela UI atual; alcançável por automação/teste/futuro consumidor da API. Correção: checar existência e falhar antes de inserir a movimentação.

### FUNC-03 (Média) — Estorno de parcela entra como "Receita do mês"
Ao reduzir "Parcelas já pagas", o estorno é uma `Transacao` de `Entrada` com `Categoria.Compras` (`CartaoCreditoService.cs:211-221`). Como o dashboard soma todas as entradas exceto categorias de meta, o mês exibe receita inflada. Adicionalmente: nenhum `cartao_pagamento` é removido — o rastro de pagamentos fica divergente de `parcelas_pagas`. **Correção:** o estorno não deve virar receita (usar categoria neutra ou fluxo de estorno explícito que devolva também o `cartao_pagamento` correspondente e a movimentação original), ou a tela não deve permitir redução direta sem passar por estorno formal.

### FUNC-04 (Baixa — UX de erro) — Editar empréstimo recebido após gastar o dinheiro
Renomear/revalorar um "Pedi emprestado" cuja entrada já foi gasta falha com "Saldo insuficiente" — tecnicamente correto (o estorno exigiria saldo), mas a mensagem não explica *por que* um simples rename está bloqueado. Melhorar: detectar o caso (tipo=PediEmprestado + saldo insuficiente no estorno) e explicar: "não é possível alterar porque a entrada já foi consumida; exclua e recrie" ou oferecer fluxo alternativo.

### FUNC-05 (Média — risco aceito, reavaliar) — "Emprestei" sem validação de saldo
D-15 documenta que a saída de "Emprestei" não exige saldo (modelo de comprometimento herdado da D-10). Com D-17 (cartão passou a validar), a exceção ficou anacrônica: o mesmo app valida cartão e não valida empréstimo. Não é bug no sentido de divergir do documentado — é uma **inconsistência de produto** que merece decisão explícita (validar também, ou manter e documentar na própria tela).

### FUNC-06 (Baixa) — Exclusão de transação não diferencia "origem"
Mesmo sem o FUNC-01, o botão "Excluir" na tela de Transações é indiferente a movimentações que são efeitos colaterais de outra entidade. Mesmo correção.

### FUNC-07 (Info) — Onboarding inexistente
Primeiro uso: dashboard zerado, sem dica de "cadastre seu saldo inicial em Carteiras". Atrito de ativação em app cuja proposta é \u201ccontrole financeiro pessoal\u201d. Sugestão: card de boas-vindas descartável no primeiro uso.

### FUNC-08 (Info) — Consistência de idioma e moeda
ok — tudo pt-BR, `R$`, datas dd/MM/yyyy, parsing tolerante (`1.234,56`, `1234,56`, `1.005`).

## 4. Fluxos críticos validados ponta a ponta (via testes existentes)

- Entrada → meta → resgate → exclusão com bloqueio de saldo negativo — verde.
- Compra parcelada → pagar → amortizar → excluir → estorno completo com conservação do centavo — verde.
- Empréstimo → excluir → estorno da movimentação — verde.
- Backup diário — criado, idempotente no mesmo dia, poda em 7 — verde.

E os três fluxos que **não** estão cobertos: FUNC-01, FUNC-02, FUNC-03 (ver Seção 6).

## 5. Recomendações priorizadas

1. **[P1]** FUNC-01: bloquear exclusão de transação vinculada com mensagem orientativa; adicionar `Guard` no serviço + teste.
2. **[P1]** FUNC-02: falhar explicitamente quando `id` de empréstimo não existe.
3. **[P2]** FUNC-03: redesenhar o estorno de parcela (categoria neutra + vínculo ou remoção do `cartao_pagamento` correspondente); decidir produto: proibir reduzir "parcelas já pagas" para baixo sem estorno assistido.
4. **[P3]** FUNC-04/05: mensagens e decisão de produto sobre saldo em "Emprestei".
5. **[P3]** Onboarding mínimo (3 passos descartáveis) e estado vazio orientado nas listas.

## 6. Testes que deveriam existir (e não existem)

1. `ExcluirTransacao_VinculadaACompra_ExigeFluxoDaCompra` (ou estorno em cascata — conforme decisão).
2. `ExcluirTransacao_VinculadaAEmprestimo_Idem`.
3. `EmprestimoService.Salvar_ComIdInexistente_FalhaSemCriarMovimentacao`.
4. `AplicarVariacaoParcelas_Reducao_NaoContaComoReceitaDoMes` (após correção de FUNC-03).
5. `ExcluirTransacao_ParcelaCartao_NaoAlteraParcelasPagas` (enquanto a regra de negócio não estiver definida, fixar o comportamento atual como caracterização).

## 7. Conclusão

O núcleo funcional é sólido e testado onde mais importa (dinheiro, rollback, metas). Os três defeitos confirmados vivem na **fronteira entre o razão (transações) e os sub-razões (cartão/empréstimo)** — exatamente onde o teste de caracterização não chegou. Corrigidos P1/P2, a funcionalidade pode ser considerada confiável para uso pessoal diário com dados reais.
