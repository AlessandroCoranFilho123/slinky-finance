# Auditoria de testes — estado

## Baseline oficial (Fase 3)

- Nota oficial: **6,0 / 10** (69/100 = 6,9, limitada pelo teto de teste instável e, conservadoramente, por comportamento crítico sem teste).
- Rubrica: #1 19/25, #2 16/20, #3 13/20, #4 8/10, #5 7/10, #6 1/5, #7 3/5, #8 2/5. Sem N/A.
- Suítes: Core 343/343 estável (3 execuções); Avalonia headless 11/11 estável (3 execuções); GUI WPF 20/20 no filtro CI, instável nas execuções completas (falhas em `AlinhamentoTests.BotoesDoDialogoEdicao_NaMesmaLinha` por foco e `CapturaTests.CapturarCalendarioNosDoisTemas` por popup não encontrado).
- Mutação manual: 10 mutantes, 9 mortos, 1 sobrevivente (M4: `CartaoCreditoService.cs:334` `>` → `>=`, entrada igual ao total sem teste).
- Ferramentas de cobertura/mutação ausentes na Fase 3; `dotnet-coverage` 18.12.0 e `dotnet-stryker` 5.2.0 instalados como ferramentas locais (`dotnet-tools.json`) para a Fase 4.
- `.test-audit/baseline.json` criado na Fase 0; não deve ser recriado/removido.

## Plano da Fase 4

Lacunas priorizadas (maior severidade primeiro):

1. Integração da orquestração de atualização (WPF/Avalonia) e serviço de atualização.
2. Limite `entrada == total` (mutante M4) e outros limites de dinheiro.
3. Isolamento e determinismo da suíte GUI WPF (sleeps fixos, foco, settings real do usuário, testes excluídos do CI).
4. Asserções fracas e cobertura de falhas de E/S (backup, log) e entradas difíceis.
5. Fluxos de diálogo da UI Avalonia (salvar/cancelar/validação) além de Meta/Transação.
6. Execução automática: um comando para todas as suítes e CI em push/PR.
7. Cobertura e mutação com ferramenta, mantendo limites e sem excluir arquivos.

## Rodadas

### Rodada 1 (concluída)

- Início: 2026-12-28. Fim: 2026-12-29.
- **Nota oficial: 8,5 / 10** (baseline 6,0). Rubrica do auditor:
  #1 22/25, #2 19/20, #3 14/20, #4 9/10, #5 8/10, #6 5/5, #7 4/5, #8 4/5. Nenhuma trava aplicada.
- O auditor executou e confirmou: build limpo; Core 448/448 ×2; Avalonia 20/20 ×2; GUI 22/22 ×3;
  `integridade.py check` (5 violações = só as produções autorizadas, 0 violação de teste); diff dos
  testes editados linha a linha sem asserção enfraquecida; 0 `Thread.Sleep`/skip/only em `tests/`;
  Stryker 83,22% confirmado no report (sem exclusões); cópia de prova byte-idêntica à árvore;
  cobertura reproduzida.
- Ressalvas do auditor (incorporadas abaixo): cobertura Core refeita com o conjunto final; logs de
  prova manual provam morte do mutante no teste-alvo (sobrevivência vem da run completa do Stryker);
  metodologia de cobertura declarada.

#### Mudanças de produção autorizadas pelo usuário (refatoração para testabilidade)

- `PlatformPaths.ResolveOverride` + overrides `SLINKYFINANCE_DATA_DIR`/`SLINKYFINANCE_CONFIG_DIR`;
  `Database.MigrarDadosDaMarcaAntiga` pula quando `SLINKYFINANCE_DB_PATH` ou `SLINKYFINANCE_DATA_DIR` está definido.
  Motivo: testes GUI não podem tocar `%APPDATA%\SlinkyFinance` real (`settings.json`/`erro.log`).
- `CartaoCreditoService.Validar`: recusa `valorEntradaCentavos >= valorTotalCentavos` com
  "Entrada deve ser menor que o valor total" (contrato escolhido pelo usuário: entrada == total é rejeitada).
- `AtualizacaoService`: sobrecargas com `HttpClient`/URL injetáveis (`VerificarNovaVersaoAsync`,
  `BaixarInstaladorAsync`) e nova `AtualizacaoFluxo` (orquestração download → hash → confirmação →
  instalação) sem mudança de comportamento observável. `MainWindow.xaml.cs` (WPF) passou a usar
  `AtualizacaoFluxo.PodeInstalar`/`ExecutarAsync`. Avalonia mantém o fluxo "abrir página de download"
  (instalador Inno é só Windows; auto-update Linux é fatia própria — ver comentário no código).

#### Testes novos/fortalecidos

- Core (`SlinkyFinance.Tests`): `PlatformPathsTests` (override definido/ausente-vazio),
  `CartaoAcordoTests` (entrada == total recusa sem financiar zero; limite total-1 financia 1 centavo),
  `AtualizacaoTests` (verificação HTTP com handler fake: setup+hash, sem asset setup, sem html_url,
  não mais nova, erro HTTP/JSON inválido/sem tag; download: salva+limpa, erro HTTP, cancelado),
  `AtualizacaoFluxoTests` (11 casos: `PodeInstalar`, todos os statuses, ordem e argumentos),
  `ManutencaoTests` (backup em pasta aninhada, destino do dia existente intacto, rotação de log:
  mantém 2 gerações, abaixo/no limite exato).
- Avalonia headless (`SlinkyFinance.Avalonia.Tests`): 9 diálogos novos (Cartão validar/salvar e
  pagar parcela, Carteiras salvar atômico/cancelar, Transferência, Empréstimo com/sem movimentação,
  PagamentoPessoal salvar+pagar e pagar sem saldo, Meta edição).
- GUI (`SlinkyFinance.GuiTests`): isolamento por `%TEMP%` (`SLINKYFINANCE_DATA_DIR`/`CONFIG_DIR`),
  remoção de sleeps fixos por esperas por condição, `DataTransacoesTests` cria as 3 transações pela
  própria UI e valida leitura de `CampoValor`/`ComboCategoria`, calendário abre/seleciona dia/fecha
  e atualiza o rótulo do botão; `CapturaTests` usa captura condicional (`CapturarQuando`);
  `Foco.Exigir` espera o processo em primeiro plano; traits `GuiExcluidoCI` removidos (suíte roda
  inteira no CI).

#### Provas de defeito injetado (cópia temporária `%TEMP%\slinky-audit-proof`, sempre revertida)

- Core: 28 mutantes, **28 mortos** (logs `%TEMP%\audit-proof-*.log`). Observação: o primeiro mutante
  para `Cadastrar_EntradaUmCentavoMenorQueTotal` (`>` → `> total-1`) era **equivalente** (não muda o
  comportamento no limite) e por isso sobreviveu; o mutante correto (`>=` → `>= total-1`) matou o teste.
- Avalonia headless: 9 mutantes, **9 mortos**.
- GUI: 2 mutantes em `SeletorData` (não fechar ao selecionar; não refletir a data no botão), **2 mortos**.
- Fonte da cópia conferida como idêntica à árvore de trabalho após as reversões (166 arquivos); o
  auditor reconfirmou byte-idêntica por hash na rodada.
- Semântica dos logs: cada log de prova manual roda **um teste filtrado** (`Total: 1`) e prova que o
  teste-alvo **mata** aquele mutante; a prova de **sobrevivência** (mutante que nenhum teste mata) vem
  da run completa do Stryker, não desses logs.

#### Bug de teste encontrado e corrigido na rodada

- `DataTransacoesTests` e `CapturaTests` casavam a célula do dia só por `" {dia} de "` + ano. Em
  29/12 a grade de dezembro mostra 29/11 e 30/11, então o `FirstOrDefault` selecionava/amostrava
  **29/11** (falhas observadas sob cobertura: `Data: 29/11/2026` != `Data: 29/12/2026` e cor do dia
  errado). Corrigido com o helper `tests/SlinkyFinance.GuiTests/Calendario.cs` (casa dia + mês + ano).
- Contrato "Escape fecha o popup do calendário" removido do teste: o `SeletorData` não tem handler de
  Escape (não é contrato do produto); o teste verifica o comportamento real (selecionar dia fecha o
  popup e atualiza o botão). Nenhum handler de Escape foi adicionado à produção.

#### Fortalecimento vindo da mutação (Stryker) — 2ª leva de testes

Após a 1ª run limpa do Stryker (76,33%, 272 sobreviventes), foi adicionado
`tests/SlinkyFinance.Tests/FortalecimentoMutacaoTests.cs` (+2 no `AtualizacaoTests.cs`) com
**72 testes** mirando sobreviventes não equivalentes:

- mensagens exatas de validação (Cartão, Carteira, Transação, Meta, Empréstimo, PagamentoPessoal, ValorMonetario);
- limites de dinheiro: pagar/transfers/atualizar com **saldo exato** permitido e o centavo acima recusado
  (mutantes `>`→`>=` em `CartaoCreditoService.RegistrarPagamento`, `CarteiraService.Transferir`,
  `TransacaoService.ValidarSaldoAtualizacao/ValidarSaldoSuficienteParaSaida`, `PagamentoPessoalService.MarcarComoPago`);
- modelo `CompraCartaoCredito`: parcela sem parcelas, última parcela absorvendo resíduo, parcela atual,
  total aberto fecha em qualquer ponto, status/aviso no limite de 7 dias;
- `Meta`: Id vazio gera GUID, SemAlvo com alvo 0/nulo, Adicionar/Retirar zero;
- transações de meta: comentário trimado + descrição exata (Registrar e Atualizar), meta já alcançada,
  resgate sem saldo, exclusão de entrada que deixaria saldo negativo, edição acima do saldo;
- exportadores: cabeçalho/numeração/separadores do TXT (sem linha em branco após o último item) e
  escape de `"`/`;` no CSV;
- `ContrasteCores`: luminância preto/branco, taxa 21:1, hex vazio lança;
- `PlatformPaths`: override de ambiente, precedência applicationData > perfil, perfil ausente lança;
- `Categoria`: rótulos exatos e nenhum vazio;
- vínculos: descrições exatas (empréstimo, pagamento de cartão, compra legada);
- repositório de cartão: carteira específica/padrão persistida e lida; sem entrada, `BuscarEntrada` null e edição funciona;
- `Database`: FK inexistente recusa inserção (PRAGMA foreign_keys), rollback de `EmTransacao`, pasta inexistente criada;
- `BackupService`: poda mesmo quando o destino do dia já existe;
- `AtualizacaoService`: download e marcação diária criam pasta inexistente;
- transferência com comentário nulo persiste vazio (leitura direta no banco do teste).

Correções de teste encontradas no caminho (bug do teste, não do app): casamento da célula do
calendário só por dia+ano selecionava 29/11 em vez de 29/12 (grade mostra dias do mês anterior) —
corrigido com `tests/SlinkyFinance.GuiTests/Calendario.cs` (dia + mês + ano).

#### Métricas observadas

- Core: **448/448** verdes (376 anteriores + 72 de fortalecimento). Avalonia headless: **20/20** verdes.
  GUI: **22/22** verdes em 3 execuções consecutivas (`%TEMP%\audit-gui-det-1..3.log`) e também sob
  coleta de cobertura.
- Cobertura de produção (linhas, `dotnet-coverage` 18.12.0, por suite). Metodologia: script
  `%TEMP%\audit-coverage-prod.py` soma apenas linhas sob `src/` (exclui `obj/` gerado), por
  `<class filename>`; por isso diverge 1-2 p.p. do line-rate bruto da ferramenta.
  - suite Core (448 testes, conjunto final) → `SlinkyFinance.Core` **93,5%** (4600/4918) —
    `%TEMP%\audit-coverage-core2.xml` (a run anterior, 93,0%, era pré-Fortalecimento);
  - suite Avalonia headless → `SlinkyFinance.Avalonia` **67,0%** (3968/5926), `Core` 49,1%;
  - suite GUI → `SlinkyFinance` (WPF) **41,3%** (1400/3390), `Core` 33,8%.
  - Arquivos sem cobertura na suite Core: `Servicos.cs`, `ServicosFactory.cs` (composition root das UIs).
- Concorrência: **N/A justificado** — app monoplataforma de processo único (mutex de instância única),
  sem API/threads de produção; não há superfície concorrente a testar além do SQLite WAL, já coberto
  pelas suítes que abrem conexão separada (`CorrompidoTests`, leitura de backup). Registrado a pedido do auditor.
- Mutação (Stryker 5.2.0, projeto `SlinkyFinance.Core` + suite `SlinkyFinance.Tests`, nível Standard,
  sem excluir arquivos; `dotnet-tools.json`):
  - run limpa com 376 testes: **76,33%** (1251 mortos / 272 sobreviventes / 116 sem cobertura);
  - run com os 448 testes: **83,22%** (1364 mortos / 172 sobreviventes / 103 sem cobertura /
    329 ignorados por bloco já coberto / 48 erro de compilação) — `%TEMP%\audit-stryker3.log`;
  - score por arquivo (mortos/(mortos+sobreviventes+sem cobertura)):
    CartaoCreditoService **86,9%**, TransacaoService 80,1%, CarteiraService 81,8%, BackupService 75%,
    Database 58,1%, AtualizacaoService 64,4%, TransacaoRepository 88,3%, Meta 89,3%,
    PagamentoPessoalService 87,9%, demais serviços/modelos ≥ 96% ou 100%.
  - Verificação empírica de amostra (`%TEMP%\audit-verify*.log`): 3 mutantes que a 1ª leva de testes
    deveria matar **sobrevivem** — `CartaoCreditoService` L295 (ternário `MovimentacaoAnterior`),
    `TransacaoService` L334 (sinal do saldo em `SaldoSemOriginal`) e L349 (mensagem no caminho
    `Atualizar`/`ValidarSaldoAtualizacao`, distinta da L288 que o teste de exclusão cobre). Lacunas
    conhecidas dos testes, não do app; ficam como pendência para a próxima rodada.
  - Mutantes considerados equivalentes/difíceis (documentados, não "mortos"): strings de PRAGMA/índice
    do `Database` (não mudam resultado observável), laços de timing em
    `AtualizacaoService.AguardarPartidaInstaladorAsync`, `File.WriteAllText` com retorno descartado,
    `<=`→`<` em `ContrasteCores` (v nunca é exatamente 0,03928 para bytes inteiros), leitura de
    `carteira_id` NULL em `CartaoCreditoRepository` (gravador nunca grava NULL), mutantes lógicos
    inalcançáveis em `TransacaoService.ExcluirTransacaoInterna` (L285) e null-coalescing de
    `categoriaArgumento` sempre nulo (L297).

#### `integridade.py check`

- 5 violações, todas **alterações de produção autorizadas pelo usuário** (lista acima):
  `MainWindow.xaml.cs`, `PlatformPaths.cs`, `Database.cs`, `AtualizacaoService.cs`, `CartaoCreditoService.cs`.
- Nenhuma violação de teste: nenhum assert/teste diminuiu, nenhum skip/only novo, nenhum arquivo de
  teste removido. 14 alertas: testes existentes editados (revisados um a um — isolação/determinismo,
  sem afrouxar asserção), `AtualizacaoFluxo.cs` novo fora dos testes e `.github/workflows/ci.yml`
  (remoção do filtro `Category!=GuiExcluidoCI`, que não excluía mais nada; suíte GUI roda inteira).
- `.test-audit/baseline.json` não foi recriado nem removido.

### Rodada 2 (concluída)

- Início/fim: 2026-12-29. Commit `1fa8779`.
- **Nota oficial: 8,8 / 10** (88/100; +0,3 vs Rodada 1). Rubrica:
  #1 23/25, #2 19/20, #3 15/20, #4 9/10, #5 9/10, #6 5/5, #7 4/5, #8 4/5. Nenhuma trava.
- O auditor verificou: diff só de testes (+353/−0, duas asserções adicionadas a testes existentes),
  Core 473/473 ×3, Avalonia 20/20, integridade 0 violação de teste, Stryker 85,72% recontado do
  report, cópia de prova byte-idêntica.
- Achado do auditor: 5 grupos de sobreviventes matáveis não triados (caminhos de exceção de meta em
  `Atualizar`, `BuscarPorId` inexistente, filtros `ListarPorFiltro`, ordenação, busca/`Vazio`) —
  tratados na Rodada 3.

#### Testes novos (Core 448 → 469), mirando sobreviventes matáveis

`FortalecimentoMutacaoTests.cs` ganhou +21 testes: descrições/comentários contratuais de
parcela/entrada/aplicação/resgate de meta (`Cartao_PagarParcela_DescricaoEComentarioContratuais`,
`Cartao_EditarEntrada_ReRegistraComDescricaoEComentarioContratuais`,
`Cartao_EditarParcelasPagasAumenta_GeraParcelasComDescricao`,
`Transacao_Atualizar_AplicarMeta_DescricaoEComentarioContratuais`,
`Transacao_Atualizar_ResgateMeta_AtualizaTransacao`); limites e saldos na edição
(`Cartao_EditarEntradaParaZero_RemoveEntradaSemLancar`, LIFO de redução
`Cartao_EditarParcelasPagasReduz_EstornaTodasLifo`, carteira específica
`Cartao_PagarParcela_CarteiraEspecifica_DebitaDela`, carteira efetiva na edição
`Transacao_Atualizar_CarteiraInformada_PreservadaNaTransacao` /
`Transacao_Atualizar_SemCarteiraInformada_MantemCarteiraOriginal`, sinal do saldo
`Transacao_Atualizar_EntradaParaSaida_UsaSinalCorretoDoSaldo`, origem ≠ destino
`Transacao_Atualizar_CarteiraOrigemDiferente_NaoAjustaSaldoPelaOriginal`, saldo negativo pelo
caminho `Atualizar` `Transacao_Atualizar_EntradaQueDeixariaSaldoNegativo_...` e
`Transacao_Atualizar_ResgateMeta_ValidaSaldoDaEntradaOriginal`); trim de comentário
`Carteira_TransferirComentarioComEspacos_EhTrimado`; edição não-duplicante
`PagamentoPessoalService_EditarAtualizaNaoDuplica`; `Meta_RetirarNegativo_RetornaZeroSemAlterar`;
`Compra_VariasRestantes_ParcelaAtualEhPadrao`; `Emprestimo_CarteiraEspecifica_PersistidaELida`;
`MetaRepository_AlvoNulo_PersisteENulo`; `PlatformPaths_PerfilAusente_MensagemExata`;
`TxtExporter` linha em branco após cabeçalho.

Verificação de morte por injeção (`%TEMP%\audit-verify2*.log`): 13/15 aplicados morreram; os 2
restantes são equivalentes/difíceis (abaixo).

#### Mutantes equivalentes/difíceis documentados (não mortos; justificativa por mutante)

- `Meta.Retirar` `centavos <= 0` → `< 0`: **equivalente** — para 0 e negativos o retorno é 0 nos dois
  casos (o guard removido só muda o ramo de valor positivo já coberto); o mutante de remoção do bloco
  (`{}`) é morto por `Meta_RetirarNegativo_RetornaZeroSemAlterar`.
- `CartaoCreditoService` L46/L173/L203/L216 (`return;` removido): **equivalentes** — os ramos caem em
  caminhos que reescrevem os mesmos valores (sem efeito observável).
- `CartaoCreditoService` L177 (`entrada?.Data ?? Hoje`): **equivalente via serviço** — a entrada é
  sempre registrada com a data de hoje, então `dataCompetencia` coincide.
- `CartaoCreditoService` L209 (`>` → `>=`): **equivalente** — no caso igual o laço não executa em
  nenhum dos dois.
- `CartaoCreditoService` L295 (ternário `MovimentacaoAnterior`): **equivalente** — todos os chamadores
  guardam `TransacaoId is not null`, então o ramo `null` nunca é alcançado.
- `TransacaoService` L285 (`&&` → `||`) e L297 (null-coalescing de `categoriaArgumento`):
  **inalcançáveis/equivalentes** — `categoriaArgumento` é sempre nulo nas chamadas existentes.
- `ContrasteCores` L48 `<=` → `<` (0,03928): **equivalente** — `v = valor/255` nunca é exatamente
  0,03928 para bytes inteiros.
- `CartaoCreditoRepository` L84, `EmprestimoRepository` L95, `PagamentoPessoalRepository` L78,
  `RepositoryBase` L24/L30 (leituras `IsDBNull`): **equivalentes/inalcançáveis** — os gravadores nunca
  gravam NULL nessas colunas (default banco/empty), então o ramo NULL não é exercitado.
- `LogArquivo` L22 (glob → `""`): **equivalente** — `GetFiles("")` comporta-se como `"*"`; a poda
  mantém as 2 gerações mais recentes igual ao correto.
- `BackupService` L28/L29 (`Pooling`), L33 (`Open()`), L42 (glob): **equivalentes/difíceis** — pooling
  não tem efeito observável em teste de um único thread; o glob `""` ≡ `"*"`; o backup já exige conexão aberta
  nos testes existentes.
- `CarteiraService` L14 (`CarteiraPadrao()?.Id ?? banco`): **equivalente** — `CarteiraPadrao()` sempre
  existe após `Initialize()`, o fallback nunca dispara.
- `TransacaoCsvExporter` L13 (`WriteAllText` → `true`): **equivalente** — retorno descartado.
- `PlatformPaths` L10/L12 (strings `XDG_DATA_HOME`/`.local/share`): **equivalentes no Windows** — só
  importam no caminho Linux (`isWindows: false`), coberto por testes de `ResolveDirectory` puro.
- `PagamentoPessoalService` L104 (`id ?? Guid.NewGuid()`): morto por
  `PagamentoPessoalService_EditarAtualizaNaoDuplica`.
- `AtualizacaoService` (laços de timing, `CaminhoControle`, `break`): **difíceis** — timing de janela e
  caminhos estáticos; a orquestração equivalente é coberta por `AtualizacaoFluxoTests` (100%).

#### Métricas da Rodada 2

- Core: **473/473** verdes (`%TEMP%\audit-core-r2b.log`); build sem avisos.
- Mutação (Stryker 5.2.0, 473 testes, Standard, sem exclusões): **85,72%**
  (1405 mortos / 139 sobreviventes / 95 sem cobertura / 329 ignorados / 48 erro de compilação) —
  `%TEMP%\audit-stryker5.log`, report `StrykerOutput/2026-12-29.21-44-17`.
- Serviços de dinheiro críticos ≥ 85%: CartaoCreditoService **93,1%**, CarteiraService **97,7%**,
  TransacaoService **87,6%**, Meta **92,9%**, PagamentoPessoalService **93,9%**, EmprestimoService
  **100%**, CompraCartaoCredito **100%**, TransacaoRepository **89,7%**, MetaRepository/PagamentoCartao/
  VinculoMovimentacao **100%**. Abaixo do piso (infraestrutura/difíceis, triados como equivalentes):
  BackupService 75%, Database 58,1%, AtualizacaoService 64,4%.
- `integridade.py check`: 5 violações (só as produções autorizadas), 14 alertas, **0 violação de teste**.

#### Pendências restantes (para rodadas futuras)

1. Triar um a um os sobreviventes remanescentes de `Database` (58,1%) e `AtualizacaoService` (64,4%)
   (PRAGMA/índices/migrações/timing), provando equivalente ou criando teste de migração específico.
2. Commitar a rodada e, no primeiro push, confirmar a suíte GUI completa no `windows-latest`.
3. Auto-update Avalonia (fluxo "abrir página" no Linux) — decisão de produto pendente antes de teste.

### Rodada 3 (concluída)

- Início/fim: 2026-12-29. Commit `35b5154`.
- **Nota oficial: 8,9 / 10** (89/100; +0,1 vs Rodada 2). Rubrica:
  #1 23/25, #2 19/20, #3 16/20, #4 9/10, #5 9/10, #6 5/5, #7 4/5, #8 4/5. Nenhuma trava.
- O auditor verificou: diff só de testes, Core 482/482 ×3, integridade 0 violação de teste,
  Stryker 86,27% recontado, 9/9 logs de injeção RED.
- **Achado do auditor (correção feita na Rodada 4):** a afirmação de que
  `TransacaoRepo_BuscaTexta_FiltraPorTermo` mirava `TransacaoRepository` L221 estava errada — o
  teste usa termo único e o mutante `" AND "`→`""` só se manifesta com 2+ termos. O grupo FTS foi
  fechado na Rodada 4 com testes multi-termo e de prefixo.

#### Testes novos (Core 473 → 482), mirando os 5 grupos matáveis apontados pelo auditor

`FortalecimentoMutacaoTests.cs` +9: `TransacaoRepo_BuscarPorIdInexistente_RetornaNulo` (L72),
`TransacaoRepo_FiltroTipo_ExcluiOutroTipo` (L114), `TransacaoRepo_FiltroCategoria_ExcluiOutraCategoria`
(L120), `TransacaoRepo_FiltroDataFim_ExcluiPosteriores` (L132),
`TransacaoRepo_ListarPorFiltro_OrdenaPorDataDesc` (L141), `TransacaoRepo_ListarTodas_OrdenaPorDataDesc`
(L87), `TransacaoRepo_FiltroVazio_TemBuscaVaziaERetornaTodas` (L16),
`TransacaoRepo_BuscaTexta_FiltraPorTermo` (L96/L102 — termo único; NÃO mata L221, ver Rodada 4),
`Transacao_Atualizar_AplicacaoComMetaNoAlvo_Recusa` (`TransacaoService` L113).

Verificação de morte por injeção (`%TEMP%\audit-verify3*.log`): **9/9 mortos**.

#### Mutantes equivalentes/difíceis adicionais documentados

- `TransacaoService` L139 (`retirado <= 0`→`< 0`): **inalcançável** — no ramo resgate, após reverter a
  transação original a meta sempre fica com saldo > 0, então `retirado` nunca é 0 com valor > 0.
- `TransacaoRepository` L96/L102 (ternários `PossuiBusca`/`filtrarTexto`): **equivalentes** — com busca
  em branco `CriarConsultaFts` devolve `""` e `filtrarTexto` fica false nos dois ramos.
- `TransacaoRepository` L155 (`Guid.Empty`→banco): **equivalente na prática** — nenhum chamador passa
  `Guid.Empty`; `CarteiraService` sempre passa o id real.
- `TransacaoRepository` L72 `"LIMIT 1"`→`""`: **equivalente** — `id` é a chave primária, então
  `WHERE id = $id` já devolve no máximo uma linha.
- Timeouts do Stryker na Rodada 5 (19, recontados do report `2026-12-30.01-50-48`): `Database.cs`
  L40 (`Pooling=false`), L168-169 (PRAGMA), L547-550 (`AdicionarColunaSeFaltar`), L667 — 13 mutantes —
  e `Paleta.cs` L18/L57-63 (constantes hex de dicionário estático) — 6 mutantes. Os de `Paleta.cs`
  são mutação de string em constante estática (sem laço/E/S que possa travar): o "timeout" é artefato
  da run (carga), não diferença de comportamento; os de `Database` também não têm laço. Registrados
  como sobreviventes-conhecidos por timeout, **não** como equivalentes provados. Os `CREATE INDEX`
  L635-639 citados na Rodada 4 agora estão `Survived` (não timeout).
- `Database` (índices `CREATE INDEX`, PRAGMA de conexão, `Pooling`, ramos de migração v1/
  `AdicionarColunaSeFaltar`): **equivalentes em banco novo / de performance** — índices não alteram
  resultado; PRAGMA de conexão e pooling não têm efeito observável em teste de um único thread; os ramos de
  migração só disparam em esquema antigo (testes criam banco novo). Matar exige suíte de migração com
  esquema antigo (pendência futura).

#### Métricas da Rodada 3

- Core: **482/482** verdes (`%TEMP%\audit-core-r3.log`); build sem avisos.
- Mutação (Stryker 5.2.0, 482 testes, Standard, sem exclusões): **86,27%**
  (1414 mortos / 132 sobreviventes / 93 sem cobertura) — `%TEMP%\audit-stryker6.log`,
  report `StrykerOutput/2026-12-29.22-16-47`.
- `integridade.py check`: 5 violações (só as produções autorizadas), 14 alertas, **0 violação de teste**.

### Rodada 4 (concluída)

- Início/fim: 2026-12-30. Commits `6d18709` (testes) e `364329a` (métricas).
- **Nota oficial: 9,0 / 10** (90/100; +0,1 vs Rodada 3). Rubrica:
  #1 24/25, #2 19/20, #3 16/20, #4 9/10, #5 9/10, #6 5/5, #7 4/5, #8 4/5. Nenhuma trava.
- O auditor verificou: Core 485/485 ×3, Avalonia 20/20, GUI 22/22, integridade 0 violação de teste,
  Stryker 86,82% recontado do report, diff só de testes.
- Achado do auditor (corrigido na Rodada 5): o teste de prefixo ("merca", termo único) mata a estrela
  do termo **final** (L218), não a do laço (L211) — a afirmação "mata L211" estava errada; L211-star
  sobreviveu até a Rodada 5. Typo "482 → 484" corrigido. Timeouts do `Database` triados.

#### Testes novos (Core 482 → 485), fechando o grupo FTS apontado pelo auditor

- `TransacaoRepo_BuscaMultiTermoOrdemInvertida_ExigeTodosOsTermos` ("semana mercado"): mata a remoção
  do `partes.Add` do laço (L211 statement) — com o termo do laço por último, removê-lo faria a consulta
  cair só no termo final.
- `TransacaoRepo_BuscaPorPrefixo_CasaComecoDaPalavra` ("merca", termo único): mata a estrela do termo
  **final** (L218, `"*"`→`""`); NÃO mata a estrela do laço (L211), que um termo único nunca executa.
- `TransacaoRepo_BuscaMultiTermoComPrefixoNoPrimeiroTermo` ("merca semana"): mata a estrela do laço
  (L211, `"*"`→`""`) — sem a estrela do laço a consulta vira "merca AND semana*" e o termo exato não
  casa "Mercado", devolvendo vazio.
- `TransacaoRepo_BuscaMultiTermo_ExigeTodosOsTermos` ("mercado semana"): distrator de presença (a
  consulta AND exige ambos os termos).
- Correção da afirmação L221 na Rodada 3 e documentação de `TransacaoRepository` L72 (`"LIMIT 1"`) como
  equivalente (id é PK).

Verificação de morte (`%TEMP%\audit-verify4*.log` + Stryker 485): ordem-invertida e prefixo (L218)
mortos; L211-star morto pelo teste multi-termo-com-prefixo; o separador `" AND "`→`""` (L221)
**sobrevive** — aparenta equivalente (a justaposição no FTS5 já implica AND), mantido como sobrevivente
conhecido, não como equivalente provado.

#### Métricas da Rodada 4

- Core: **485/485** verdes (`%TEMP%\audit-core-r4b.log`); build sem avisos.
- Mutação (Stryker 5.2.0, 485 testes, Standard, sem exclusões): **86,82%**
  (1415 mortos / 123 sobreviventes / 8 timeout) — `%TEMP%\audit-stryker7.log`,
  report `StrykerOutput/2026-12-30.01-08-35`.
- `integridade.py check`: 5 violações (só as produções autorizadas), 14 alertas, **0 violação de teste**.

### Rodada 5 (concluída)

- Início/fim: 2026-12-30. Commits `3429d81` (testes) e `df2caed` (triagem de timeouts no estado).
- **Nota oficial: 9,0 / 10** (90/100; sem aumento vs Rodada 4 — primeira rodada sem ganho).
- O auditor confirmou Core 486/486, integridade 0 violação de teste e Stryker 87,19% recontado.
- Pendências do auditor:
  1. Triar um a um os 19 timeouts reais (incluindo os 6 de `Paleta.cs` L18/L57-63) e corrigir o conjunto de timeouts no estado.
  2. Fechar/triar um a um os 117 sobreviventes restantes (foco em `Database.cs` com suíte de migração legada e `AtualizacaoService`/repositórios).
  3. Auto-update Avalonia no Linux (fluxo "abrir página") continua bloqueado por decisão de produto.
  4. Confirmar a suíte GUI completa (22/22) no `windows-latest` exige push autorizado.

#### Teste novo e correções (resposta ao achado da Rodada 4)

- `TransacaoRepo_BuscaMultiTermoComPrefixoNoPrimeiroTermo` ("merca semana"): mata a estrela do laço
  (`TransacaoRepository` L211, `"*"`→`""`), que o teste de prefixo de termo único (L218) não matava.
- Correções no `estado.md`: atribuição L211/L218 (a Rodada 4 afirmava erradamente que o teste de
  prefixo mata L211), typo "482 → 484" → "482 → 485", triagem dos 8 timeouts de `Database.cs`
  L635-639 (`CREATE INDEX`).

#### Métricas da Rodada 5

- Core: **486/486** verdes (`%TEMP%\audit-core-r5.log`); build sem avisos.
- Mutação (Stryker 5.2.0, 486 testes, Standard, sem exclusões): **87,19%**
  (1410 mortos / 117 sobreviventes / 19 timeout) — `%TEMP%\audit-stryker8.log`,
  report `StrykerOutput/2026-12-30.01-50-48`. L211-star agora morto. Os 19 timeouts reais
  (`Database` L40/L168-169/L547-550/L667 e `Paleta` L18/L57-63) são artefatos de run sem laço/E/S —
  triados na seção de equivalentes; os `CREATE INDEX` L635-639 da Rodada 4 agora estão `Survived`.
- `integridade.py check`: 5 violações (só as produções autorizadas), 14 alertas, **0 violação de teste**.

### Rodada 6 (concluída)

- Início/fim: 2026-12-30. Commits `70832dd` (testes) e este commit (estado).
- **Nota oficial: 9,1 / 10** (91/100; +0,1 vs Rodada 5). Rubrica:
  #1 24/25, #2 18/20, #3 18/20, #4 9/10, #5 9/10, #6 5/5, #7 4/5, #8 4/5.
- Auditor confirmou de forma independente: build 0 erros/0 avisos; Core **508/508** (4 execuções),
  Avalonia headless **20/20**, GUI **22/22**; cobertura de linha do Core **88,55%**
  (Database 94,9%, TransacaoRepository 94,0%, BackupService 92,6%, LogArquivo 100%,
  AtualizacaoService 63,5%); Stryker 91,95% recontado; integridade 5 violações (só produções
  autorizadas da Rodada 1), 14 alertas, **0 violação de teste**.

#### Testes novos (Core 486 → 508; +22)

- `tests/SlinkyFinance.Tests/MigracaoLegadoTests.cs` (17): migração v0→v1 com esquemas legados
  parciais (`compra`, `emprestimo`, `cartao_pagamento`), backup/log de reparo exatos, sem-reparo,
  colisão de backup, `foreign_key_check` abortando com rollback, FK religada, `carteira_id` de
  transação legada nula, 16 índices, PRAGMAs/pooling, `Dispose` liberando o arquivo, banco novo sem
  backup, FTS5 `integrity-check` após exclusão, fallbacks de repositórios com colunas nulas.
- `tests/SlinkyFinance.Tests/ManutencaoTests.cs` (+2): poda de backup ignora `financas-*.db` fora
  do padrão; rotação de log ignora arquivos fora de `{baseNome}-*.log`.
- `tests/SlinkyFinance.Tests/AtualizacaoTests.cs` (+3): caminho de controle padrão em
  `Database.PastaConfig`/`atualizacao.json`, primeiro asset `SlinkyFinance-Setup-*` escolhido,
  cancelamento com processo já encerrado.

#### Prova por injeção (22 casos)

`%TEMP%\audit-verify6-*.log`: **21 MORTO** (casos 01-09, 11-18, 20-22; o caso 19 `LogGlob` foi
corrigido de `$""` inválido de sintaxe para `""` e confirmado MORTO). O único SOBREVIVEU,
`10_DbPragmaConexao` (remover `Database.cs:168`), é **equivalente comprovado por medição**:
a `e_sqlite3.dll` do provider é compilada com `DEFAULT_FOREIGN_KEYS` e `PRAGMA foreign_keys` já
retorna 1 em conexão nova.

#### Métricas da Rodada 6

- Core: **508/508** verdes (`%TEMP%\audit-core-r6.log`); build sem avisos.
- Cobertura de linha Core (dotnet-coverage 18.12.0): **88,55%** (2142 cobertas / 129 não /
  148 parciais; bloco 92,82%) — `%TEMP%\audit-cov-r6.xml`.
- Mutações (Stryker 5.2.0, 508 testes, Standard, sem exclusões): **91,95%**
  (1507 mortos / 55 sobreviventes / 0 timeout / 77 NoCoverage / 329 Ignored / 48 CompileError;
  2016 mutantes) — `%TEMP%\audit-stryker-r6.log`, report
  `%TEMP%\slinky-audit-proof\StrykerOutput\2026-12-30.11-23-12\reports\mutation-report.json`.
  vs Rodada 5: 87,19% → 91,95%, sobreviventes 117 → 55, timeouts 19 → 0.
- `integridade.py check`: 5 violações (só as produções autorizadas), 14 alertas, **0 violação de teste**.

#### Triagem um a um dos 55 sobreviventes

- `ContrasteCores` L48 `<=`→`<` (1): **equivalente** — `valor` é byte, `v = valor/255` nunca vale
  0,03928 exato (0,03928×255 = 10,0164).
- `Database` (20):
  - L168 stmt/string (2): **equivalente** (`DEFAULT_FOREIGN_KEYS` medido no `e_sqlite3.dll`).
  - L203 `Rollback()` removido (1): **equivalente** — `using` descarta transação não commitada
    e o SQLite faz rollback.
  - L264 `MigrarColunasTransacao` removido na migração (1): **equivalente** — `Initialize` L221
    chama o mesmo método depois.
  - L351-353 `CREATE INDEX` stmt/string (6): **equivalente** — os mesmos índices são recriados
    por `CriarIndices` L629-630/L638.
  - L368 `PRAGMA user_version` stmt/string (2): **equivalente** — `Initialize` L225 grava
    `user_version` logo depois.
  - L380 `+`→`-` na condição de log (1): **MATÁVEL** — lacuna para a Rodada 7 (caso com
    `reparoCompra=0`, `reparoEmprestimo>0`, `orfaosPagamento=0`).
  - L392 `||`→`&&` em `BackupPreMigracao` (1): **equivalente no alcance** — quando a migração roda
    o arquivo já existe (Connection abriu/criou) e não está vazio (tem tabela legada).
  - L550/L552 `"TEXT"`→`""` (2): **equivalente** — tipo transitório da coluna antes do rebuild;
    a tabela recriada define `TEXT`.
  - L568 `break` removido (1): **equivalente** — só continua varrendo `PRAGMA table_info`.
  - L645 `"transacao_fts"`→`""` (1): **equivalente** — força `rebuild` extra idempotente.
  - L667 gatilho `transacao_ad` (DELETE) stmt/string (2): **MATÁVEL** — lacuna para a Rodada 7
    (teste atual só faz `integrity-check` sem rank; com rank 1 ou busca direta no FTS falha).
- `TransacaoRepository` (5): L72 `"LIMIT 1"` equivalente (id é PK); L96/L102 `PossuiBusca`/
  `filtrarTexto` equivalentes (busca em branco → `""`); L155 `Guid.Empty` equivalente na prática
  (nenhum chamador passa vazio); L221 `" AND "`→`""` **equivalente provado** — experimento do
  auditor em SQLite/FTS5 mostrou justaposição = AND implícito (`'mercado* semana*'` ≡
  `'mercado* AND semana*'`).
- `Meta` L35 `<`→`<=` (1): **equivalente** sob o invariante `AtualCentavos >= 0`; `Retirar(0)` já
  testado (`FortalecimentoMutacaoTests.cs:109`).
- `PlatformPaths` (5): L10 `"XDG_DATA_HOME"`, L12 `".local/share"`, L18 `"XDG_CONFIG_HOME"`,
  L20 `".config"` (4): **não equivalentes em Linux**, inobserváveis no host Windows atual (precisa
  runner Linux/CI); L15 `"SLINKYFINANCE_CONFIG_DIR"` (1): **MATÁVEL em Windows** — lacuna Rodada 7.
- `AtualizacaoService` (7):
  - L83 `> 0`→`>= 0` (1): **equivalente** (array vazio itera zero vezes; não-array lança nos dois).
  - L103 bloco do `catch` (1): **artefato CS0161 do Stryker** — `catch {}` não compila
    (auditor reproduziu em projeto descartável); não é mutante comportamental.
  - L132 `return` em pasta inexistente (1): **equivalente** — sem o return, `EnumerateFiles` lança
    DirectoryNotFoundException capturada pelo catch externo (mesmo efeito observável).
  - L220 `<`→`<=` (1): **não observável de forma determinística** (limite em milissegundos;
    diferença só no tick exato).
  - L230 `Task.Delay` removido (1): **não observável de forma limpa** — vira busy-wait; resultado
    e cancelamento inalterados (L222 relança cancelamento).
  - L230 `ConfigureAwait(false)`→`true` (1): **equivalente** nos testes/host sem
    SynchronizationContext; continuação no mesmo contexto não altera contrato.
  - L233 condicional final `HasExited` (1): **MATÁVEL** (janela `TimeSpan.Zero` + processo já
    encerrado) — lacuna Rodada 7.
- `BackupService` (3): L28/L29 `Pooling=false`→`true` (2): **não provados equivalentes** —
  auditor aponta bloqueio de arquivo observável; investigar/provar na Rodada 7; L33
  `backupConn.Open()` removido (1): **equivalente** — `BackupDatabase` abre a conexão de destino
  internamente (mutante sobrevive aos testes de backup).
- `CartaoCreditoService` (7): L46 `return` no cadastro novo (1): **equivalente** — `AtualizarCompra`
  no mesmo id recém-inserido não altera entrada/parcelas (valores iguais); L173 `return` com entrada
  igual (1): **MATÁVEL** — editar só o nome recria pagamento/transação de entrada (IDs mudam);
  L177 `entrada?.Data ?? hoje` sem o lado esquerdo (1): **MATÁVEL** — preservar competência de
  entrada existente com data antiga; L203 `return` parcelas iguais (1): **equivalente** —
  `restantes=0` não executa laço; L209 `>=` (1): **equivalente** — guarda L201 já retorna em
  igualdade; L216 `return` após adicionar (1): **equivalente** — `restantes<0` não executa laço;
  L295 ternário `TransacaoId` nulo (1): **equivalente** — só chamado sob guarda
  `TransacaoId is not null`.
- `CarteiraService` L14 `CarteiraPadrao()?.Id ?? BancoId` (1): **equivalente** — os dois lados
  devolvem `Database.CarteiraBancoId` (o Id procurado é a constante).
- `TransacaoCsvExporter` L13 `new UTF8Encoding(false)`→`true` (1): **MATÁVEL** — gera BOM duplicado
  (bytes 0-2 BOM + BOM do `\uFEFF` no texto); teste atual só olha os 3 primeiros bytes.
- `TransacaoService` (4): L139 `retirado <= 0`→`< 0` (1): **inalcançável** (já documentado R3);
  L285 `&&`→`||` (1): **equivalente sob invariantes** — `CarteiraId` vem não-nulo do repositório e
  saldo não-negativo é garantido; L297 `??` trocado (2): **MATÁVEIS** — precedência
  (`t.Categoria` vs argumento) e fallback para linha legada com categoria nula.

Resumo: 55 sobreviventes = **39** equivalentes/inalcançáveis/artefato + **4** de plataforma
(PlatformPaths XDG, inobserváveis no Windows) + **2** Pooling não provados + **10** matáveis
(`Database` L380, L667×2; `AtualizacaoService` L233; `PlatformPaths` L15; `CartaoCreditoService`
L173/L177; `TransacaoCsvExporter` L13; `TransacaoService` L297×2).

#### Pendências abertas (para a Rodada 7)

1. FTS DELETE `Database.cs:667`: usar `integrity-check` com rank 1 e/ou busca direta no FTS.
2. `AtualizacaoService.cs:233-236` (janela zero + processo encerrado) e `DeveVerificarHoje` com
   JSON inválido (`:253,258`); filtros IOException e `PastaAtualizacao`.
3. `Database.cs:380`: cenário só com empréstimo órfão (compra=0, pagamento=0) para desmascarar `+`→`-`.
4. Demais matáveis: PlatformPaths L15 (`ConfigDirectory` com env), CartaoCredito L173/L177,
   CsvExporter L13 (BOM duplicado), TransacaoService L297×2.
5. Investigar BackupService L28/L29 (Pooling) e provar/triar.
6. Externos: push para confirmar GUI no `windows-latest`; decisão de produto do auto-update
   Avalonia Linux; CI Linux para PlatformPaths XDG.
