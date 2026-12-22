# 06 — Auditoria de Testes e Cobertura

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** `tests/SlinkyFinance.Tests` (266 testes, executados nesta auditoria: **266/266 verde**) e `tests/SlinkyFinance.GuiTests` (15 testes; **13/13 verde** com os 2 filtros de CI; 15/15 executáveis localmente exceto DataTransacoes).
**Método:** execução real das suítes em Release; inspeção do conteúdo e da arquitetura dos testes; conferência cruzada com `docs/REGRESSAO.md` e inventários existentes.

---

## 1. Veredito

**Cobertura de comportamento forte nos caminhos de dinheiro** (cartão/acordo, metas, rollback, legado) e **guardas de regressão de primeira linha**, incluindo testes de UI e de tokens visuais — raro em app pessoal. As lacunas: **nenhum número de cobertura de linhas/ramos é medido**, a suíte de GUI roda com 2 exclusões no CI, e **justamente os defeitos encontrados nesta auditoria (órfãos de `transacao_id`) não têm nenhum teste** — a suíte testa o caminho feliz do vínculo, não sua remoção.

**Nota: 7,5/10.** Nota ancorada em: suíte extensa e verde (+), testes de UI reais com FlaUI (+), ausência de medição de cobertura (−), exclusões no CI e ausência de testes de integridade referencial (−).

## 2. Inventário executado e medido

```
dotnet test tests/SlinkyFinance.Tests -c Release   → Aprovado! 266, 0 falhas (~35 s)
dotnet test tests/SlinkyFinance.GuiTests -c Release \
    --filter "FullyQualifiedName!~Navegacao_Alcancar & FullyQualifiedName!~DataTransacoes"
                                                   → Aprovado! 13, 0 falhas (~2 min)
dotnet test tests/SlinkyFinance.GuiTests --list-tests → 15 testes no total
```

| Suíte | Classes | Foco |
|---|---|---|
| Unit/integração (266) | `TransacaoServiceTests` (16), `CartaoAcordoTests` (16), `RecursosNovosTests` (22), `PlanejamentoFinanceiroTests` (15), `PagamentoPessoalTests` (12), `AuditoriaExternaTests` (16), `AuditoriaTests` (14), `DatabaseTests` (7), `ConsistenciaProjetoTests` (5), `ContrasteTests` (2), `CarteiraServiceTests` (6), `ExporterTests` (6), `ValorMonetarioTests` (6 teorias+fatos), `FormatacaoTests` (3), `ManutencaoTests` (5), `PagamentoPessoalTests`… | Regras de dinheiro, migração, FTS, rollback, exportadores |
| GUI (15) | `AcessibilidadeTests` (2), `AlinhamentoTests` (2), `CapturaTests` (3, cores por pixel), `CorrompidoTests` (1), `GuiTests` (6), `DataTransacoesTests` (1) | Navegação, diálogo, tema, contraste renderizado, app corrompido |

`TestApp` provisiona SQLite real em pasta temporária por teste (`Guid` por diretório) — estratégia correta: testa o SQL de verdade, inclusive triggers FTS.

## 3. Pontos fortes

1. **Rastreabilidade bug → teste → documento**: `docs/REGRESSAO.md` mapeia 13 classes de bug a guardas; ex.: mojibake → `ConsistenciaProjetoTests.Fontes_SaoUtf8Estrito`; regressão de cor → `CapturaTests` por pixel; manifest → teste de XML.
2. **Dinheiro sob teste de conservação**: `TR_CenarioMisto_ConservaODinheiroTotal`, `CicloCompletoEntradaParcelasExclusao_ConservaODinheiro` — invariantes, não só exemplos.
3. **Rollback real**: `Atualizar_ComValidacaoFalha_FazRollbackCompleto`, `AtualizacaoComposta_FalhaNaSegundaEtapa_RollbackTotal`.
4. **Migração Java→C# coberta** (`Initialize_MigraBancoLegadoSemColunasNovas`) — o risco de maior blast radius é o único testado ponta a ponta.
5. **GUI tests** incluem verificação pixel-a-pixel de cores em dois temas e scan de acessibilidade UIA — raro e sofisticado.

## 4. Constatações

### TEST-01 (Alta) — Nenhum teste cobre a exclusão de transação vinculada
O defeito BD-01/FUNC-01 (exclusão via tela de Transações órfã `cartao_pagamento.transacao_id` / `emprestimo.transacao_id`) passa despercebido porque:
- os testes de exclusão (`ExcluirTransacao_DeAplicacaoMeta_*`) cobrem só o caminho de meta;
- nenhum `[Fact]` exclui uma transação e verifica o estado de `compra`/`emprestimo`/`cartao_pagamento`.
**Ação:** adicionar 3 testes de regressão (um por vínculo) + o teste que esta auditoria executou manualmente (órfão confirmado).

### TEST-02 (Média) — Cobertura de linhas/branches não é medida
Não há `coverlet` nem coleta de cobertura no CI. A afirmação "266 testes" não diz nada sobre o que ficou descoberto. **Ação:** adicionar `coverlet.collector` + upload de relatório; meta inicial de não regredir abaixo do baseline medido (não fixar 80%/90% cego — fixar "≥ baseline").

### TEST-03 (Média) — 2 de 15 testes GUI excluídos do CI
`Navegacao_AlcancarTodasAsVisoes` (sensibilidade a foco/sessão) e `DataTransacoesTests` (semente por segunda conexão invisível à conexão WAL já aberta — limitação documentada em SF-058). O primeiro pode ser estabilizado (retry/ordem), o segundo exige redesenhar o teste (semear via a própria conexão do app exposta para testes). Enquanto isso, a cobertura real de navegação no CI é menor do que o número sugere.

### TEST-04 (Baixa) — GUI tests dependem de máquina física
`CapturaTests` exige sessão interativa e tema Windows controlável; frágil em sessões remotas/bloqueadas; o CI aceita flake ocasional documentado. Mitigação: marcar `[Trait("Category","GUI")]` e relatar separadamente — hoje o filtro é por nome (`FullyQualifiedName!~`), frágil a renomear.

### TEST-05 (Baixa) — Sem teste de caracterização para `EmprestimoService.Salvar` com id inexistente
Cenário BD-02 confirmado por esta auditoria; zero cobertura. **Ação:** teste "Salvar com id inexistente lança / não cria movimentação".

### TEST-06 (Baixa) — `ValorMonetario` sem property-based testing
As tabelas de casos são boas, mas uma propriedade (`parse(format(x)) == x`, recusas nunca produzem valor) com FsCheck eliminaria a classe inteira de regressão de parsing. Opcional.

### TEST-07 (Info) — Código morto de produção não é detectado
`TransacaoService.CalcularSaldoDisponivelCentavos` sem chamadores sobrevive porque nenhum teste de API pública falha. Um analisador (ou simples grep no CI) eliminaria.

### TEST-08 (Info) — Testes GUI para diálogos destrutivos incompletos
`CartaoDialog` ("pagar parcela", amortização), `DataTransacoesTests` (datas) e `MetaDialog` não têm fluxo GUI; cobertos só no nível de serviço. Aceitável; registrar como dívida.

## 5. Matriz de cobertura por risco (julgamento da auditoria)

| Área de risco | Cobertura | Evidência |
|---|---|---|
| Dinheiro/parcelas/metas | **Forte** | `CartaoAcordoTests`, `AuditoriaExternaTests` |
| Rollback/atomicidade | **Forte** | `Atualizar_ComValidacaoFalha...`, `AtualizacaoComposta...` |
| Migração de schema | **Média-forte** | legado 2.x coberto; sem `user_version` (ver BD-05) |
| Integridade referencial cross-entidade | **Fraca** | TEST-01 |
| UI/fluxo completo | **Média** | 13 testes GUI, 2 excluídos; diálogos de pagamento sem cobertura |
| Auto-update | **Parcial** | `F5/F6_*` cobrem parse/hash; download/instalação real não coberto (correto para CI) |
| Backup | **Forte** | `ManutencaoTests` (criação, poda, idempotência) |
| Segurança (FTS injection, CSV injection) | **Forte** | `AuditoriaTests`, `ExporterTests` |

## 6. Recomendações priorizadas

1. **[P1]** Três testes de vínculo (FUNC-01/BD-01/BD-02) — fecha a lacuna que escondeu o defeito de maior impacto desta auditoria.
2. **[P2]** Cobertura no CI com `coverlet.collector` + relatório; publicar como artefato; não travar o build inicialmente.
3. **[P2]** Migrar exclusões de CI para `[Trait]`; investigar estabilização de `Navegacao_AlcancarTodasAsVisoes`.
4. **[P3]** Redesenhar `DataTransacoesTests` para semear via conexão do app (ou `Database` compartilhado por DI de teste) e religá-lo ao CI.
5. **[P3]** Avaliar FsCheck para `ValorMonetario`.

## 7. Conclusão

Suíte melhor que a média para o porte, com cultura rara de regressão documentada. O paradoxo desta rodada é instrutivo: as áreas *mais* testadas (metas, cartão) escondem justamente a fronteira *não* testada (vínculo transação ↔ origem na exclusão). Com os três testes de P1 e cobertura medida, esta suíte passa de "boa" para "confiável como gate de release".
