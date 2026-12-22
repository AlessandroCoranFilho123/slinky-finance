# 02 — Auditoria de Qualidade de Código

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** `src/SlinkyFinance` (~4,8 mil linhas C# + ~2,0 mil XAML), `tests/` (~3,5 mil linhas).
**Método:** leitura integral; verificações mecânicas (build Release, `git grep`); comparação com as convenções declaradas em `docs/ARQUITETURA.md`.

---

## 1. Veredito

**Código acima da média para um projeto solo.** Zero avisos de compilação, `Nullable` habilitado, `LangVersion` moderna via SDK 10, nomes de domínio em português consistentes, XML-doc nos pontos difíceis, e um culture-aware de verdade (pt-BR forçado). Os defeitos encontrados são de **consistência local**, não de concepção.

**Nota: 7,5/10.**

Verificações executadas:

| Verificação | Resultado |
|---|---|
| `dotnet build SlinkyFinance.slnx -c Release` | 0 avisos, 0 erros |
| Todos os `.cs` UTF-8 estrito (guardado por teste) | OK (testado na suíte) |
| Lint/analisadores configurados | **Nenhum** (`.editorconfig` ausente, sem `AnalysisLevel`) |
| `TreatWarningsAsErrors` | Não |
| Warnings como erros no CI | Não |

## 2. Pontos fortes

1. **Mensagens de erro de domínio em pt-BR, específicas e acionáveis** ("Saldo insuficiente", "Meta já alcançada"), sempre como `ArgumentException` com texto único — facilita assert em teste e exibição direta na UI sem tradução.
2. **Dinheiro nunca é `double`/`float`**: valores são `long` centavos; parsing via `decimal` exato com regex estrita (`ValorMonetario`), incluindo guard de 28 dígitos que evita `OverflowException` vazando como 500 genérico (corrigido na rodada D-03/D-16 e coberto por `ValorMonetarioTests`).
3. **Imutabilidade onde importa**: `Transacao`, `CompraCartaoCredito` etc. são `record`s posicionais; `with` expressions para reajustes.
4. **Nulos sob controle**: `Nullable=enable`; `ArgumentNullException.ThrowIfNull` usado nos pontos certos; `is not null`/`??` consistentes.
5. **Comentários explicam "porquê", não "o quê"** — ex.: por que a exclusão exclui a original antes de validar o saldo (`TransacaoService.cs:101-104`); por que `Effect` é proibido em contêiner (`Global.xaml:58-61`). Raro e valioso.
6. **Importância dada a encodings**: teste dedicado `ConsistenciaProjetoTests.Fontes_SaoUtf8Estrito` — institucionaliza a lição do bug de mojibake.
7. **Recursos de tema e ícones atrás de fachadas** com cache (`Icones.CarregarTintido`), `Freeze()` em bitmaps.

## 3. Constatações

### COD-01 (Média) — Duplicação da lista de categorias por tipo
`TransacaoDialog.xaml.cs:14-20` redefine `CategoriasEntrada`/`CategoriasSaida`, duplicando `Categoria.CategoriasValidas()` (`Models/Categoria.cs`). As duas precisam mudar juntas; já existe precedente de divergência resolvida por teste (SF-029). Fonte única no domínio + binding na View eliminaria a classe de bug.

### COD-02 (Média) — `TransacaoDialog` e `EmprestimoDialog` duplicam o "toggle gêmeo"
A coreografia dos botões Entrada/Saída (SF-003) está implementada quase idêntica nos dois diálogos (`TransacaoDialog.xaml.cs:83-113`, `EmprestimoDialog.xaml.cs:53-73`). Extrair um controle/ comportamento comum (`ToggleExclusivo`) ou pelo menos um helper estático reduziria a chance de os dois divergirem.

### COD-03 (Baixa) — "7 dias" espalhado como literal
`7` aparece em `DashboardView.xaml.cs:56`, `CartoesView.xaml.cs:25`, `APagarView.xaml.cs:23`, `DashboardView.xaml.cs:66`, além do limiar de 7 dias dentro de `CompraCartaoCredito.CalcularStatusVencimento` e `PagamentoPessoal.CalcularStatusVencimento` (`<= 7 ? Laranja`). Uma constante `DiasAlertaVencimento = 7` em um único lugar evita divergência silenciosa (app mudaria o banner mas não as cores, ou vice-versa).

### COD-04 (Baixa) — Valor `Guid.Empty → carteira padrão` espalhado por `?? Database.CarteiraBancoId` / `?? Database.CarteiraDinheiroFisicoId`
Ocorrências em TransacaoService, CartaoCreditoService, EmprestimoService, PagamentoPessoalService, repositories e Views (≥ 12). Funciona, mas perpetua o acoplamento da UI/serviços à constante de dados (ver ARQ-02).

### COD-05 (Baixa) — Código morto/API não exercitada
`TransacaoService.CalcularSaldoDisponivelCentavos()` (`TransacaoService.cs:144`) não tem chamadores. Candidato a remoção. `MetaService.CalcularProgressoPercentual`, `CalcularRestante`, `ContarMetasConcluidas` são exercitados só por testes — API pública especulativa (YAGNI); manter ou remover, mas conscientemente.

### COD-06 (Baixa) — Encadeamento de métodos longos no hot path de escrita
`CartaoCreditoService.AtualizarCompra` → `ReajustarEntrada`/`AplicarVariacaoParcelas`/`ReajustarMovimentacaoLegado` (linhas 146-222) mistura três políticas distintas (entrada, parcelas, legado) num único método com efeitos colaterais múltiplos. Legível hoje pelo tamanho, mas é o ponto mais provável de regressão em manutenção futura. **Sugestão:** extrair cada política para método testável isoladamente (os testes F2 já cobrem o comportamento — falta a separação estrutural).

### COD-07 (Info) — Sem `.editorconfig`, sem analyzers, sem `AnalysisLevel`
Nenhuma regra de estilo imposta; a consistência atual depende de disciplina. Risco: o próximo contribuidor (ou futura automação) introduz divergência silenciosamente. Recomendar `.editorconfig` mínimo + `AnalysisLevel=latest-recommended` e `AnalysisMode=All` apenas como avisos.

### COD-08 (Info) — Mensagens de exceção misturam idioma de mecanismo e de domínio
Ex.: `"Valor deve ser positivo"` vs `"Saldo insuficiente"` — ambos em pt-BR, ok. Porém algumas antigas mensagens de infraestrutura (`ArgumentException` para "Meta não encontrada") seriam mais corretas como `KeyNotFoundException`/`InvalidOperationException`. Impacto: cosmético; o tratamento por tipo (`catch (ArgumentException)`) nas telas depende desse contrato informal — documentá-lo ou tipar exceções de domínio (`SaldoInsuficienteException : Exception`) tornaria o contrato explícito.

### COD-09 (Info) — Comentários de "rodada de auditoria" (`// AUD-xxx`, `// SF-xxx`, `// D-nn`)
Valiosos como rastro de decisão, mas acoplam o código a documentos externos que envelhecem. OK enquanto `docs/auditoria*/` existir; considerar consolidar num `DECISIONS.md` único no futuro (ver 11 — Documentação).

## 4. Estilo e legibilidade

- Convenções seguidas de forma consistente: `_campoPrivado`, `PascalCase` públicos, `var` quando o tipo é óbvio, métodos curtos (mediana < 30 linhas). Uma exceção notória: `CartaoCreditoService` com 301 linhas — o maior arquivo de regra de negócio; coeso, mas no limite.
- Interpolação SQL apenas com constantes de classe (`$"SELECT {Colunas}..."`) — seguro e legível.
- XAML: atributos ordenados de forma razoavelmente consistente; tokens de design centralizados (D-21) — destaque positivo raro em XAML corporativo.

## 5. Riscos de manutenção imediata

1. Duplicação de categorias (COD-01) e do toggle (COD-02) — corrigir em conjunto.
2. Ausência de analyzers — primeira divergência de estilo passará despercebida (COD-07).
3. `CartaoCreditoService` concentrando 3 políticas (COD-06) — crescer aqui torna o teste E2E de cartão ainda mais indispensável.

## 6. Recomendações priorizadas

| # | Ação | Esforço |
|---|------|--------|
| 1 | Eliminar `CategoriasEntrada/Saida` da View; ler de `Categoria.CategoriasValidas` | 30 min |
| 2 | `.editorconfig` + `<AnalysisLevel>latest-recommended</AnalysisLevel>` (sem warnings-as-errors inicialmente) | 1 h |
| 3 | Extrair constante `DiasAlertaVencimento` | 15 min |
| 4 | Extrair `ToggleExclusivo` compartilhado | 1 h |
| 5 | Remover código morto (COD-05) | 15 min |
| 6 | Tipar exceções de domínio (opcional, ganho de contrato) | 2 h |

## 7. Conclusão

Qualidade de código **boa, com dívida localizada e conhecida**. Nada bloqueia evolução; os itens acima são de higiene e prevenção de regressão, não de correção urgente. O padrão de qualidade é sustentado por testes e por disciplina de revisão — que deve ser preservada quando o projeto crescer.
