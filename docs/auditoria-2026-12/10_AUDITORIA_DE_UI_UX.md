# 10 — Auditoria de Interface e Experiência do Usuário (UI/UX)

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** XAML (Views, Diálogos, Temas), code-behind de UI, acessibilidade, fluxos de interação, mensagens de erro, estados vazios, descoberta de funcionalidades.
**Método:** inspeção de XAML/code-behind; referência aos testes de GUI/contraste (CapturaTests, ContrasteTests, AcessibilidadeTests); verificação de capturas versionadas (usadas, não regeneradas nesta auditoria).

---

## 1. Veredito

**Interface cuidada, consistente e acessível acima da média para WPF pessoal** — tokens de design centralizados, contraste WCAG AA verificado por teste automatizado, temas claro/escuro sem flash, ícones tingidos por tema, textos em pt-BR, máscara monetária tolerante. Os defeitos de UX são de **fluxo e de conteúdo**, não de acabamento visual: estados vazios inexistentes, ausência de onboarding, confirmações destrutivas inconsistentes e uma armadilha de erro (empréstimo recebido) sem orientação.

**Nota: 7,5/10.** Nota ancorada em acessibilidade verificada (+) e na lacuna de estados vazios/onboarding/desfazer (−).

## 2. O que está maduro (verificado)

| Área | Evidência |
|---|---|
| Contraste WCAG AA (≥4,5:1) nos dois temas | `ContrasteTests` (pares de cores travados por teste); paleta grafite D-21 |
| Sem `Effect` em contêiner (texto sempre nítido) | `ConsistenciaProjetoTests.XamlSemEffectEmConteiner`; `REGRESSAO.md §12` |
| Tokens de design únicos | `Global.xaml`: raios 8/6/3, escala tipográfica 11–34, um `FontFamily`; teste proíbe literais |
| Navegação por teclado | Escape fecha diálogos (`IsCancel`), Enter ativa item de lista (`InteracaoLista.EnterNoSelecionado`), `Focus` inicial em campo de valor |
| Acessibilidade nomeada | `AutomationProperties.Name` nos seletores de data; `AcessibilidadeTests` varre o UIA (nome em controles interativos) |
| Status sem depender só de cor | Vencimentos mostram texto ("Vence em 3 dia(s)", "Vencido há 2 dia(s)") além da cor |
| Ícones por tema | `CarregarTintido` preserva alpha e troca RGB; barra lateral e diálogos coerentes nos dois temas |
| Calendário customizado legível nos 2 temas | `SeletorData` + testes de pixel (`CapturaTests`) |
| Moeda/data pt-BR em toda a app | `Formatacao` única; parsing tolerante (`1.234,56`, `1234,56`) |
| Janelas filhas sempre com `Owner` | Todos os diálogos recebem `Owner` — sem janelas órfãs |
| Tamanho mínimo e DPI | `MinWidth=960/MinHeight=600`, `PerMonitorV2` no manifest |
| Instância única com foco na janela existente | Mutex + `SetForegroundWindow` (F3) |

## 3. Constatações

### UX-01 (Média) — Nenhum estado vazio ("empty state") nas listas
Todas as listas (`TransacoesView`, `MetasView`, `CartoesView`, `EmprestimosView`, `APagarView`) renderizam em branco quando não há dados — sem mensagem orientativa ("Nenhuma transação ainda — clique em + Nova transação"). `ItemsSource` vazio = área morta silenciosa. Para um app cujo público inclui primeiro acesso, isso gera confusão ("quebrou?"). Solução padrão: `TextBlock` sobreposto com visibilidade por `Items.Count`.

### UX-02 (Média) — Ação destrutiva com aparência de "seguro": botão "Limpar" dos filtros
O botão "Limpar" usa `BotaoPerigo` (estilo de perigo, vermelho) para uma ação **não destrutiva** (`TransacoesView.xaml:73`). O mesmo estilo sinaliza "Excluir" em outros diálogos. O usuário aprende que vermelho = descartável, banalizando o alerta real. Trocar por `BotaoSecundario`.

### UX-03 (Média) — Confirmação de exclusão onipresente, mas sem "o que acontece depois"
Os diálogos de exclusão dizem o que acontece (bom: ex.: "Pagamentos registrados serão estornados") — porém a **transação vinculada** (cartão/empréstimo) pode ser excluída pela tela de Transações **sem aviso nem rastro** (FUNC-01). Do ponto de vista de UX, o usuário não tem como saber que a ação corrompe o cartão.

### UX-04 (Média) — Mensagem de erro inalcançável/enganosa no erro de saldo
Nos fluxos de edição (empréstimo recebido já gasto; reduzir entrada de cartão), o usuário que só quer **renomear** recebe "Saldo insuficiente" — tecnicamente correto, comunicativamente opaco. Sugestão: mensagem contextual por operação (ver FUNC-04).

### UX-05 (Baixa) — Onboarding inexistente no primeiro uso
Sem dados, o Dashboard mostra zeros e cartões vazios. Nenhum convite a criar a primeira carteira/saldo/meta. Um banner dispensável ("Comece por Carteiras → defina seu saldo inicial") reduziria abandono no primeiro minuto.

### UX-06 (Baixa) — Atalhos de teclado ausentes além de Enter/Escape
`Ctrl+N` (nova transação), `Ctrl+1..6` (navegação), `Ctrl+E` (exportar) seriam ganhos de produtividade baratos. Hoje a navegação exige mouse.

### UX-07 (Baixa) — `DatePicker` customizado sem atalho "hoje/ontem"
Registrar transação de ontem (caso comum) exige abrir o calendário e navegar — botões "Hoje"/"Ontem" ao lado do campo reduziriam atrito. O componente `SeletorData` é próprio; extensão é local.

### UX-08 (Baixa) — Texto de atualização hard-coded
"O instalador tem cerca de 45 MB" (`MainWindow.xaml.cs:144`) fica desatualizado a cada release. Usar o `Content-Length` real da resposta HTTP (já detectável) ou remover o número.

### UX-09 (Baixa) — Sinais de foco e seleção em listas dependem do tema
`ListBox` com estilo customizado herda seleção do tema; no tema claro, `BrushNavSelecionado` suave pode ter contraste marginal sobre `BrushSidebar` para texto pequeno (verificar par 4,5:1 nos tokens `BrushNavSelecionadoTexto` — hoje verificado no teste de contraste, ok). Apenas registrar que o teste cobre o par.

### UX-10 (Info) — Ícones sem rótulo textual em botões só-ícone?
Não há botões só-ícone na app (bom para acessibilidade cognitiva). O botão de tema usa ícone + texto ("Tema escuro"). Manter o padrão.

### UX-11 (Info) — Inconsistência de idioma em mensagens
Todas as mensagens estão em pt-BR coerente; termos como "Parcelas já pagas", "A pagar" seguem o vocabulário do usuário final. OK.

### UX-12 (Info) — Desfazer inexistente
Exclusões são definitivas (com confirmação). `Ctrl+Z` global está fora de escopo; registrar como desejável para a tela de transações (a mais usada).

## 4. Heurísticas de Nielsen — checklist rápido

| # | Heurística | Avaliação |
|---|---|---|
| 1 | Visibilidade do estado | Boa (saldos, progresso de meta, parcelas pagas/restantes) |
| 2 | Correspondência com o mundo real | Boa (pt-BR, R$, dd/MM/yyyy, "Salário", "A pagar") |
| 3 | Controle e liberdade | Média — sem desfazer; confirmações presentes |
| 4 | Consistência e padrões | Boa (tokens, estilos únicos, diálogos padronizados) |
| 5 | Prevenção de erros | Boa na digitação (máscara, validação), fraca na integridade referencial (FUNC-01) |
| 6 | Reconhecimento em vez de memorização | Boa (rótulos sempre visíveis; sem ícone sem texto) |
| 7 | Flexibilidade e eficiência | Baixa-média (sem atalhos; sem busca global Cmd/Ctrl+K) |
| 8 | Estética minimalista | Boa (D-20/D-21; sem efeitos gratuitos) |
| 9 | Reconhecer, diagnosticar e recuperar de erros | Média (erros claros; porém FUNC-04 é críptico) |
| 10 | Ajuda e documentação | Baixa (sem ajuda in-app; README é para desenvolvedor, não para o usuário final) |

## 5. Recomendações priorizadas

1. **[P1]** Corrigir FUNC-01 (via código, não via UI) e só então UX-03 some sozinho.
2. **[P2]** Estados vazios com ação primária por tela ("Adicionar transação", "Criar primeira meta", …) — 6 pontos, ~1 arquivo de estilo + 6 linhas cada.
3. **[P2]** Mensagem de erro contextual para empréstimo recebido (UX-04/FUNC-04).
4. **[P3]** "Limpar" com estilo secundário (UX-02); onboarding dispensável de 1 tela (UX-05); atalhos básicos (UX-06); "Hoje/Ontem" no seletor (UX-07); tamanho real do instalador no diálogo de update (UX-08).
5. **[P4]** Ajuda in-app mínima (F1 abre README de uso ou link para o repositório).

## 6. Conclusão

Visualmente, o app está maduro e até sofisticado (design tokens, testes de contraste/pixel). A próxima fronteira de qualidade percebida pelo usuário não é estética — é **fluxo**: estados vazios, mensagens de erro que orientam a decisão certa e proteção contra a única ação destrutiva sem rede (FUNC-01).
