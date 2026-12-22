# 12 — Auditoria de Escalabilidade e Manutenibilidade

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** capacidade de crescer em dados, em funcionalidades e em contribuidores; custo de mudança; dívida técnica estrutural.
**Método:** análise de acoplamento/coesão, pontos de extensão, limites empíricos (volume de dados, nº de telas), histórico de evolução (12 rodadas de auditoria em ~1 ano), e custo estimado das mudanças mais prováveis.

---

## 1. Veredito

Para o que o projeto é — um **aplicativo desktop pessoal, um usuário, um autor** — a arquitetura escala bem. Os limites reais não estão no SQLite nem no WPF, mas em três eixos: **integridade referencial mantida por convenção** (não por schema), **ausência de rede de proteção automatizada de regressão visual/comportamental além do que existe**, e **fator/risco de conhecimento concentrado em uma pessoa** com decisões documentadas apenas em pt-BR solto em 60+ arquivos Markdown.

**Nota: 7,0/10.** Nota ancorada em extensibilidade boa por feature (+) e acoplamento transversal e risco de conhecimento (−).

## 2. Escalabilidade de dados

| Eixo | Estado | Limite prático estimado | Evidência |
|---|---|---|---|
| Linhas em `transacao` | Sem paginação; índices corretos; FTS5 | **~10⁵–10⁶ linhas** sem degradação perceptível em buscas/filtros do dia a dia | `AuditoriaExternaTests.Volume_10MilTransacoes_ConsultasRapidas` verde; planos de consulta usam índices (ver 05-PERFORMANCE) |
| Tamanho do arquivo .db | WAL + `secure_delete`; backup diário integral | ~centenas de MB antes de o backup diário ficar caro (cópia full) | `BackupService` |
| Conexões concorrentes | 1 conexão, single-user | 1 — por design | mutex `Local\SlinkyFinance.SingleInstance` |
| Usuários simultâneos | 1 (arquivo local) | N/A — fora do escopo por definição | — |
| Transações/mês típico (uso pessoal) | ~100–500 | décadas de uso sem atingir o limite | — |

**Gargalos previsíveis se o uso crescer:**
1. `ListarPorFiltro` materializa tudo (sem paginação) — ok até ~10⁵ linhas;
2. `ListarResumos` N+1 (3N queries) — ok para N pequeno (carteiras são 2 por padrão);
3. Backup diário copia o arquivo inteiro — com WAL grande, considerar `VACUUM INTO` ou backup incremental só se o banco passar de ~500 MB.

## 3. Escalabilidade de funcionalidades (custo de adicionar features)

O caminho para uma feature nova (ex.: "investimentos") é hoje:
1. Model em `Models/`; 2. Repository em `Data/`; 3. Service em `Services/`; 4. View + dialog em `Views/`; 5. Registro em `Servicos.cs`; 6. Testes em `tests/`.

**Fricções conhecidas nesse caminho:**
- **ESC-01 (Média) — Sem ponto único de migração de schema.** Cada feature que altera schema adiciona `ALTER TABLE ... IF NOT EXISTS` ad hoc em `Database.Initialize`. Sem `user_version`, não há como ordenar ou reverter. Com 3 migrações isso funciona; com 10, quebra. (Ver BD-05.)
- **ESC-02 (Média) — Sem injeção de dependência por interface.** Serviços dependem de repositórios concretos. Adicionar um segundo banco (ex.: sincronização futura) exigiria tocar todos os construtores. Para o escopo atual: aceitável; para qualquer ambição de multi-dispositivo: bloqueador.
- **ESC-03 (Baixa) — Acoplamento View → `Database` constants** (ARQ-02): cada nova tela nasce acoplada ao schema físico (GUIDs fixos). Correção pontual listada na Auditoria 01.
- **ESC-04 (Baixa) — Duplicação de padrões de tela**: cada diálogo reimplementa validação, `MostrarErro`, `FormatarAoSair`, toggle Entrada/Saída. Um `DialogBase` cortaria ~30% do código de `Views/Dialogs/` e eliminaria a classe de bug "um diálogo esqueceu a validação".

**Custo estimado por feature típica hoje:** 0,5–2 dias (incluindo testes) — bom para o porte; degradaria linearmente sem as correções acima.

## 4. Escalabilidade de equipe (fator ônibus)

- **1 autor** (104 commits), conhecimento concentrado. Mitigações já existentes: `REGRESSAO.md` (excepcional), `ARQUITETURA.md`, `DECISOES_PRODUTO.md`, testes como especificação executável.
- **Risco:** toda a convenção (pt-BR, IDs `SF-`/`D-`, pastas de auditoria) é tácita; um segundo contribuidor levaria dias para se orientar — e produziria as divergências de estilo apontadas nas auditorias 02/11.
- **Ações:** `CONTRIBUTING.md` de 1 página (setup, `dotnet test`, convenções, onde ficam as decisões), `docs/README.md` como mapa, e as guardas automáticas (editorconfig + analyzers) para que convenção não dependa de leitura.

## 5. Dívida técnica inventariada (consolidado das 11 auditorias anteriores)

| # | Dívida | Origem | Custo de pagar | Urgência |
|---|---|---|---|---|
| 1 | Vínculos `transacao_id` sem FK/guard (BD-01/FUNC-01) | D-10/D-14/D-19 | Médio | **Alta** |
| 2 | `EmprestimoService.Salvar` sem checagem de existência (BD-02) | D-10 | Trivial | **Alta** |
| 3 | Estorno de parcela vira "receita" (BD-03/FUNC-03) | D-17 | Médio | Média |
| 4 | Migrações sem `user_version` (BD-05/ESC-01) | design inicial | Médio | Média |
| 5 | Sem cobertura medida (TEST-02) | — | Baixo | Média |
| 6 | Duplicação categoria/toggle (COD-01/02) | crescimento rápido | Baixo | Média |
| 7 | Sem `.editorconfig`/analyzers (COD-07/INFRA) | pressa | Baixo | Baixa |
| 8 | Documentação dispersa/desatualizada (DOC-01/02) | acumulação | Baixo | Média |
| 9 | `AppId` Inno não-GUID (INFRA-01) | legado | Trivial (mas irreversível — decidir, não mudar) | Baixa |
| 10 | `financas.db` real no diretório do repo (INFRA §4.1) | acidente | Trivial | Média |

Dívida total estimada: **~5–8 dias de trabalho** para zerar os itens de urgência média ou maior. Nenhuma dívida exige reescrita.

## 6. Manutenibilidade do código (métricas qualitativas)

| Indicador | Estado | Observação |
|---|---|---|
| Tamanho médio de arquivo | ~64 linhas/.cs; maior: `Global.xaml` (806, declarativo e coeso) | saudável |
| Maior classe de lógica | `CartaoCreditoService` (301 linhas, 3 responsabilidades) | candidato a extração, não urgente |
| Acoplamento aferido | Camadas respeitadas (Views→Services→Data); 3 violações menores (ARQ-02/03) | bom |
| Duplicação | Localizada (categorias, toggle, "7 dias") | quantificável: ~60–80 linhas |
| Cobertura de testes | Não medida; estimada alta nos caminhos de dinheiro | instalar coverlet |
| Complexidade ciclomática | Sem medir; pontos quentes: `CartaoCreditoService.AtualizarCompra`, `AtualizacaoService.VerificarNovaVersaoAsync` | revisar ao tocar |
| Clareza de erros | Mensagens de domínio pt-BR, específicas | boa |
| Onboarding de código | `TestApp` como exemplo executável de uso dos serviços | excelente |

## 7. Caminhos de evolução

1. **Curto prazo (1–2 semanas):** fechar itens 1–3 da dívida; `user_version`; cobertura no CI; `docs/README.md`; mover `financas.db`.
2. **Médio prazo (1–3 meses):** `DialogBase`; extrair `PagamentoEstornoService`; `.editorconfig` + analyzers; dependabot; CHANGELOG; guia de usuário.
3. **Longo prazo (se o produto crescer):** migração para MVVM real (CommunityToolkit.Mvvm) **somente se** a UI crescer >2×; extração de `Infrastructure` (SQLite) atrás de interface para permitir testes sem I/O; sincronização multi-dispositivo **não** recomendável sem reescrita da camada de dados (conflito de IDs offline, resolução de concorrência) — manter escopo single-device.
4. **Nunca/raro:** reescrever em outra stack; "modernizar" para microserviços; trocar SQLite por servidor — nada disso se paga neste contexto.

## 8. Indicadores para acompanhar (leading indicators)

- Nº de achados P1/P2 reabertos por auditoria (meta: 0).
- % de testes GUI excluídos do CI (meta: 0, hoje 2 de 15 por mecanismo de filtro).
- Idade média das dependências (via Dependabot).
- Contagem de `SF-`/`D-` sem teste de regressão associado (meta: 0; hoje pelo menos os 3 desta rodada).
- Tempo de `dotnet test` completo (hoje ~2,5 min; alarme se > 5 min sem necessidade).

## 9. Conclusão

O projeto demonstra **manutenção disciplinada de um código pequeno**: decisões registradas, regressões testadas, camadas respeitadas. Escala horizontal (mais dados) e vertical (mais features) são suportáveis com os ajustes de baixo custo listados; escala de equipe exige apenas os artefatos de onboarding citados. O fator limitante não é técnico — é o processo de revisão, que hoje é uma pessoa; automatizar as guardas (CI + analyzers) é o maior multiplicador disponível.
