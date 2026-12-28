# 07 — Auditoria WPF e interface (GLM)

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


## XAML/bindings (leitura + execução)

- Bindings revisados: nenhum TwoWay contra propriedade somente leitura (SF-039 corrigido — barras preenchem nas capturas); `Mode=OneWay` explícito no progresso.
- Sem recursos inexistentes (build compila todos os DynamicResource; carga confirmada pelas capturas).
- Sem códigos mortos de template; estilos únicos por controle; `Condition` de MultiTrigger corrigido.
- DatePicker: template padrão do WPF restaurado (data visível — SF-017); Language pt-BR fixo app-wide (SF-019).

## Estados e eventos (executados via UIA)

- Checked/Unchecked com reconciliação manual (SF-003) — nunca sem tipo marcado.
- ValuePattern + Enter commita datas (testes de filtro); LostFocus reformata valor em todos os campos de moeda.
- Duplo clique com item sob cursor + Enter (SF-028); Escape fecha diálogos (IsCancel).
- Lista sem item selecionado no duplo-clique: não abre (corrigido).

## Layout/responsividade

- MinWidth 960/MinHeight 600; cartões iguais (`*,18,*`); `ScrollViewer` no dashboard.
- PerMonitorV2 no manifest.
- Não verificado: DPI multi-monitor real, resoluções < 960px, textos extensos extremos (limitação).

## Constatações (sem novo defeito de produto confirmado)

| ID | Constatação | Severidade |
|---|---|---|
| — | Contraste WCAG AA nas duas paletas (ContrasteTests) | (positivo) |
| — | Nomes acessíveis em todos os controles interativos (AcessibilidadeTests) | (positivo) |
| — | Bindings `async void` no MainWindow (`VerificarAtualizacaoSeNecessario`) — exceções pós-await caem no handler global; fluxo de rede silencioso em falha | (positivo/observado) |
| — | Janela "Baixando atualização" sem Owner e não cancelável (SF-046 herdado) | LOW (herdado) |

## Lacuna

Avaliação estética por pixel e Narrador físico — não executáveis aqui (limitação 16_AUDIT_LIMITATIONS).
