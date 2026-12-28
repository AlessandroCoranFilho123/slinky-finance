# Pendências — resolução 10/11/2026 (segunda rodada)

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


Estado final após a segunda rodada de execução ("faça tudo, não deixe nada pendente").
Cada item da lista original recebeu implementação ou encerramento justificado.

## Resolvidos

| # | Pendência original | Resolução |
|---|---|---|
| P1 | Testes GUI automatizados | **RESOLVIDO** — suíte FlaUI/UIA em `tests/SlinkyFinance.GuiTests` (navegação nas 5 visões, criação de transação persistida no banco, Escape fecha diálogos, tema alternado com persistência, diálogo de carteiras). Roda no CI (runner Windows com sessão interativa) e localmente via `dotnet test --filter Category=GUI` |
| P3 | Soak prolongado | **RESOLVIDO** — soak de 30 min executado com o exe publicado (ver TEST_RESULTS) |
| P5 | Instalador | **RESOLVIDO** — Inno Setup 6: `setup/SlinkyFinance.iss` gera `SlinkyFinance-Setup-3.1.0.exe` (atalhos, desinstalador, dados do usuário preservados). Ciclo instalar→executar→desinstalar testado |
| P6 | Backup embutido | **RESOLVIDO** — `BackupService`: snapshot diário via API de backup do SQLite em `%APPDATA%\SlinkyFinance\backups`, retenção de 7; desativado quando o banco é isolado por `SLINKYFINANCE_DB_PATH` |
| P7 | CI | **RESOLVIDO** — `.github/workflows/ci.yml`: build Release + testes de negócio + testes GUI no windows-latest |
| P8 | Rotação de log | **RESOLVIDO** — `erro.log` acima de 1MB é arquivado (`erro-<timestamp>.log`), mantendo 2 gerações |
| P9 | DPI por monitor / Windows 11 | **PARCIALMENTE RESOLVIDO** — manifest `PerMonitorV2` (nitidez correta em monitores com escalas diferentes) e `supportedOS` Win10/11 declarado. Execução real em Windows 11 permanece sem evidência própria (não há máquina com Win11 disponível) |
| P10 | Acessibilidade | **PARCIALMENTE RESOLVIDO** — todos os controles principais possuem nome acessível (validado pela suíte FlaUI, que localiza controles por AutomationId/nome); tooltips completos e revisão de contraste seguem como melhoria incremental |

## Encerrados com justificativa

| # | Pendência original | Encerramento |
|---|---|---|
| P2 | Busca FTS com infixo CJK | **DECISÃO TÉCNICA: não alterar.** O tokenizer `trigram` corrigiria CJK, mas degrada buscas curtas pt-BR (o caso de uso real do aplicativo exige termos de ≥3 caracteres e muda semântica de prefixo). CJK é cenário irrelevante para o público do app. Comportamento documentado em AuditoriaTests |
| P4 | Assinatura digital do executável | **EXTERNO AO CÓDIGO** — exige certificado de assinatura (custo anual + identidade do publisher). Procedimento quando decidido: comprar certificado OV/EV, assinar `signtool sign /fd SHA256 /tr <timestamp> dist\SlinkyFinance.exe` e o instalador; as notas de release já publicam o SHA-256 como compensação atual |

## Novos itens observados nesta rodada

- A suíte GUI requer sessão interativa (mouse/teclado): em máquina em uso ativo pelo usuário, a automação compete por foco. Recomendação prática: rodar via CI ou em janela de inatividade (`dotnet test --filter Category=GUI`).
- `dotnet sln add` do SDK 11 RC falha com .slnx em pastas de solução — solução editada em XML diretamente (bug da ferramenta, não do projeto).

## Pendências restantes após a rodada 3 (estado final em 11/11/2026)

Itens **encerrados** na rodada 3: verificação visual (capturas + análise), cenário físico SF-009, todos os 37 achados da auditoria externa (`TRIAGEM_EXTERNA.MD`).

| # | Pendência | Tipo | Próxima ação |
|---|---|---|---|
| U1 | **Assinatura digital do executável** | **DECISÃO DO USUÁRIO** — exige comprar certificado code-signing (OV/EV, custo anual) | Ao decidir: `signtool sign /fd SHA256 /tr <timestamp>` no exe e no instalador; antes disso o SmartScreen exibirá aviso na primeira execução |
| U2 | Revisão das decisões D-01…D-09 | **ENCERRADA** — aprovadas pelo usuário em 11/11/2026 ("concordo com tudo"). Revertíveis mediante solicitação. |
| F1 | Parcelas pagas no cartão (D-07) | Feature nova | Modelar baixa de parcelas; "Total em aberto" passa a amortizar |
| F2 | Cartão/Empréstimos conectados a carteiras (SF-036/D) | Feature nova | Decidir se compras/empréstimos geram movimentos em carteiras |
| F3 | Instância única (mutex) ou `BEGIN IMMEDIATE` (SF-024) | Robustez | Mutex global no bootstrap é a opção mais simples |
| F4 | Windows 11, leitores de tela completos, suspensão/hibernação | Ambiente | Executar em máquina/equipamento com o cenário |
| F5 | Auto-atualização via GitHub API | Feature nova | Verificar versão na inicialização; hoje é manual via releases |

## Rodada 4 (11/11/2026) — resposta às decisões do usuário

| Pendência | Resultado |
|---|---|
| U1 assinatura digital | **ENCERRADA** — usuário decidiu não adquirir certificado (projeto não opera dinheiro real); SmartScreen pode avisar na 1ª execução |
| U2 decisões D-01…D-09 | **APROVADAS pelo usuário** ("concordo com tudo", 11/11/2026) — consolidadas em `DECISOES_PRODUTO.MD`; revertíveis mediante solicitação |
| F1 parcelas pagas | **IMPLEMENTADO** — coluna `parcelas_pagas` (migration compatível), campo no diálogo, "Em aberto" e "Parcelas por mês" amortizam; testes F1_* |
| F2 cartão/empréstimos → carteiras | **IMPLEMENTADO** (D-10) — compra gera saída do total na carteira escolhida; "Emprestei" saída; "Pedi" entrada; exclusão estorna; edição reajusta (vínculo `transacao_id`); testes F2_* |
| F3 instância única | **IMPLEMENTADO** — mutex `Local\SlinkyFinance.SingleInstance`; segunda instância traz a original à frente e encerra |
| F4 simulações | **PARCIALMENTE EXECUTADO** — varredura UIA de acessibilidade (o que leitores de tela anunciam) implementada como teste permanente (2/2); Windows 11 e suspensão/hibernação **ficam para "um dia"** (decisão do usuário) |
| F5 auto-atualização | **IMPLEMENTADO** — checagem diária silenciosa via GitHub Releases; se houver versão nova, pergunta e abre a página de download; falha de rede ignorada; testes F5_* |

## Rodada 5 (11/11/2026) — resposta às decisões do usuário (parte 2)

| Pendência | Resultado |
|---|---|
| F6 atualização automática | **IMPLEMENTADO** — além da checagem diária, o aplicativo agora **se atualiza sozinho**: baixa o instalador da release, confere o SHA-256 publicado, fecha e reinstala silenciosamente (o instalador reabre o app ao terminar). Testado de ponta a ponta localmente (instalação silenciosa, upgrade sobre instalação existente e reabertura automática) |
| Campos de data na tela de transações (dúvida do usuário) | **VERIFICADO — não faltava nada**: os campos De/Até existem, aceitam digitação e filtram de fato; a verificação virou teste permanente (`DataTransacoesTests`: 3 → 2 → 0 → 3 linhas conforme o intervalo) |
| F4 (restante) | Windows 11 / suspensão / leitor de tela físico: mantido (não simulável nesta máquina — decisão do usuário: "quem sabe um dia") |

## Rodada 8 (12/2026) — Fase A: cartão com entrada × parcelas e amortização

Auditoria de uso real do usuário (`Slinky Finance.md`): o caso Nubank (acordo de
R$ 1.386,56, entrada R$ 75,33 paga à vista, 16× de R$ 86,65) deixava o saldo
disponível negativo ao ser cadastrado, e o cartão não modelava entrada nem
amortização (pagar a última parcela adiantada com desconto).

| Item | Resultado |
|---|---|
| Saldo negativo ao cadastrar acordo | **CORRIGIDO (D-17)** — cadastro lança só a entrada; parcelas debitam quando pagas, com validação de saldo (D-04 integral) |
| Entrada × parcelas | **IMPLEMENTADO** — coluna `valor_entrada_centavos` (migration compatível), campo no diálogo, parcela calculada sobre o valor financiado |
| Amortização | **IMPLEMENTADO** — "Pagar próxima parcela" com valor informável (quitar a última adiantada com desconto); tabela `cartao_pagamento` vincula cada pagamento à sua transação |
| Resíduo de arredondamento no "Total em aberto" | **CORRIGIDO** — a última parcela absorve o resíduo (`ValorUltimaParcelaCentavos`); soma fecha exato com o financiamento em qualquer ponto do contrato |
| Registros legados (D-10) | **PRESERVADOS** — edição reajusta a movimentação do total (D-13), exclusão estorna com proteção de meta (SF-006), sem movimento por parcela; "Pagar próxima parcela" bloqueado com orientação |
| Testes | +16 (`CartaoAcordoTests`); F1/F2 reescritos para o modelo novo com guardas de legado via inserção direta — 245 unitários verdes |

## Rodada 9 (12/2026) — Fase B: design da barra lateral (D-18)

Auditoria de uso do usuário: select da navegação ruim no modo claro, ícones
roxos do side menu difíceis de enxergar, logo/título desalinhados e botões
"Carteiras"/"Transferir" sem alinhamento com o card de saldos.

| Item | Resultado |
|---|---|
| Select da navegação no claro | **AJUSTADO (D-18)** — fundo suave `#E6EBFF` + texto accent (padrão dos itens selecionados do app); no escuro mantém accent sólido + branco. Chaves `BrushNavSelecionado[Texto]` por paleta, contraste ≥ 4,5:1 travado no `ContrasteTests` |
| Ícones do side menu (roxos) | **CORRIGIDO** — recoloração em runtime preservando alpha (`Icones.CarregarTintido`): brancos no escuro, pretos no claro; reaplicados a cada troca de tema |
| Logo e título "Slinky Finance" centralizados no card da sidebar | **FEITO** (subtítulo centralizado junto, por coesão do bloco) |
| "Carteiras"/"Transferir" alinhados ao card de saldos | **FEITO** — largura dos botões = largura exata do card (Binding ao `ActualWidth`) |
| Revisão completa das cores do modo claro | **ENCERRADA (rodada 12, D-21)** — o anexo do redesign (paleta grafite escura + raios 8/6/3 + fonte) chegou e foi aplicado; o modo claro permaneceu inalterado por decisão (o anexo era do tema escuro); ver rodada 12 abaixo |

## Rodada 10 (12/2026) — Fase C: "A pagar" + lembretes de pagamento (D-19)

Pedido do usuário: anotar quem precisa pagar fora de banco/cartão (ex.: dividir
streaming com amigos, pix mensal) e notificação na tela próximo aos dias de
pagamento, valendo para cartão e para esses compromissos.

| Item | Resultado |
|---|---|
| Anotar quem pagar (fora de cartão) | **IMPLEMENTADO (D-19)** — nova sessão "A pagar": `PagamentoPessoal` (nome, valor mensal, próximo vencimento, ativo, comentário), CRUD com diálogo próprio; rastreio pela próxima ocorrência |
| Marcar como pago | **IMPLEMENTADO** — gera saída "A pagar: {nome}" (`Categoria.Outros`) validando saldo (D-04) e avança o vencimento em um mês; checkbox permite marcar pago sem lançar (quem já registrou manualmente) |
| Notificação na tela dos dias de pagamento | **IMPLEMENTADO** — banner "Próximos pagamentos" no dashboard: compras do cartão + compromissos "A pagar" vencendo em ≤ 7 dias (vencidos incluídos), cores por urgência, some quando vazio |
| Exclusão | **DECISÃO** — excluir o compromisso NÃO estorna transações dos meses pagos (dinheiro que de fato saiu; diferente do estorno D-10) |
| Conta ativa/pausada | **IMPLEMENTADO** — compromisso inativo sai dos lembretes e do "Total mensal", sem perder o histórico |
| Testes | +12 (`PagamentoPessoalTests`) — validações, pagamento com/sem lançamento, saldo insuficiente não avança vencimento, exclusão preserva transações, lembretes incluem vencidos e excluem pausados — 264 unitários verdes |

## Rodada 11 (12/2026) — texto embaçado (ClearType desligado por Effect em contêiner)

Relato do usuário: texto da UI com aspecto de "borrão", visível sobretudo no tema escuro.

| Item | Resultado |
|---|---|
| Causa raiz | `DropShadowEffect` em contêineres com texto (estilo `Card`, popup do SeletorData, template de combo) — o WPF rasteriza o subtree e desliga o ClearType |
| Correção | Removidos todos os `DropShadowEffect` e os recursos `ColorShadow`/`ShadowOpacity` de ambas as paletas; separação de cartões/popups via fundo + borda |
| Tema escuro | Textos clareados (#E9EDF6 → #F4F6FB; #97A1B8 → #A9B3C9) para compensar a perda de peso visual; contraste ≥ 4,5:1 mantido (ContrasteTests) |
| Guardas | `ConsistenciaProjetoTests.XamlSemEffectEmConteiner` (novo, varre `src/**/*.xaml`); `CapturaTests` ajustado à nova cor; REGRESSAO.MD §12 |
| Capturas | Todas as 25 regeneradas em 09/12/2026 com o tema corrigido |
| Testes | 265 unitários verdes (`dotnet test tests/SlinkyFinance.Tests -c Release`) |

## Rodada 12 (12/2026) — restyle do modo escuro (D-21)

Anexo do usuário: `Palette.Dark.xaml` (paleta grafite neutra, um accent #3B6FD4) + mockup "Slinky Finance — UI escura" (HTML; usado só como referência de cor/raio/fonte — layout/estrutura preservados, nenhum elemento removido ou adicionado). Trabalho feito na branch `ui/restyle-escuro`, em commits pequenos e verdes.

| Item | Resultado |
|---|---|
| Paleta escura | **SUBSTITUÍDA** — grafite neutro (#111214/#16171A/#1B1C20, bordas #2C2E34, campos #17181C, accent #3B6FD4); `ShadowOpacity`/`ColorShadow` do anexo **não** incorporados (D-20) |
| Modo claro | **INALTERADO em cor** — ganhou só `BrushBranco` (#FFFFFF, usado pelo `BotaoPerigo` no lugar do `#FFFFFF` fixo) |
| Raios | **TOKENIZADOS** — `RaioCard`=8, `RaioControle`=6, `RaioItem`=6, `RaioMinimo`=3; todo `CornerRadius` literal saiu do XAML |
| Fonte | **MANTIDA** (`Segoe UI Variable Display, Segoe UI`; trocar exigiria empacotar a fonte) e **centralizada** em `FontePrincipal`; escala completa 11–34 (`FonteLegenda`…`FonteHero`); literais removidos |
| Ícones de categoria/linha | **Tingidos pelo tema** (`CorIconeCategoria()` → `BrushAccentTexto`, preserva alpha); PNGs roxos destoavam da paleta neutra |
| Estados de interação | **MANTIDOS** (hover/selecionado/foco/desabilitado ajustados à paleta) |
| Guardas | `ConsistenciaProjetoTests.XamlSemLiteraisDeDesign` (novo): `CornerRadius`/`FontSize` numéricos ou fonte fora do token reprovam a suíte; `CapturaTests` com as 6 cores-âncora novas; `ContrasteTests` verde sem alteração de pares |
| Testes | 266 unitários verdes; GUI 14/15 — falha pré-existente e não relacionada (`DataTransacoesTests.SeletoresDeData_Existem_E_CalendarioAbre`, reproduzida no `main` via stash) |
| Não feito | Sem bump de versão, sem release — a mudança vai para quem usa o app apenas quando o usuário decidir publicar (Publicar.ps1) |
| Follow-up A | Sidebar: itens de navegação e botão de tema **empilhados** (ícone acima do texto, centralizados no eixo — opção "C" de mock escolhida pelo usuário; `BotaoNav` com `Padding=6,9` e `FonteNormal`) |
| Follow-up C | Ícones dos diálogos (nova transação/detalhes, transferência, empréstimo, cartão, meta, pagamento pessoal): **brancos no tema escuro** via `Icones.CarregarDeDialogo` (claro inalterado, arte original). Logo do app (CarteirasDialog/janela) mantida |
| Follow-up B | README: galeria de capturas passou a mostrar Início, Transações, Nova transação e Nova meta, todas no modo escuro |
