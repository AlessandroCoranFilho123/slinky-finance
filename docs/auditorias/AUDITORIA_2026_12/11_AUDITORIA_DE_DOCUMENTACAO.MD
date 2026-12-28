# 11 — Auditoria de Documentação

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD` e `docs/DECISOES_PRODUTO.MD`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** `README.md`, `docs/` (ARQUITETURA, REGRESSAO, SECURITY), árvore `docs/audit*` e `docs/auditoria*/`, o snapshot de ingestão anexado à solicitação (`ingest-smartfinance.txt`, 13.512 linhas) e o diagrama mermaid anexo.
**Método:** conferência de cada afirmação quantitativa e factual contra o repositório atual (build, testes, contagens, links).

---

## 1. Veredito

**Quantidade alta, honestidade acima da média, organização caótica e números desatualizados.** O projeto documenta decisões como poucos (D-01…D-21, REGRESSÃO como "memória institucional"), mas acumula **quatro árvores de auditoria sobrepostas e contraditórias** com os números reais, e o README principal diverge da realidade em pelo menos três pontos. O anexo `ingest-smartfinance.txt` descreve uma versão do repositório **anterior** à 3.6.0 e não deve ser usado como referência de estado atual.

**Nota: 6,0/10.** Nota ancorada em honestidade e rastreabilidade (+) e em dispersão/desatualização (−).

## 2. Inventário documental

| Área | Arquivos | Avaliação |
|---|---|---|
| `README.md` | 1 | Bom ponto de partida; desatualizado em números |
| `docs/ARQUITETURA.MD` | 1 | Preciso e útil; ver divergências §4 |
| `docs/REGRESSAO.MD` | 1 | Excelente (modelo a manter) |
| `docs/SECURITY.MD` | 1 | Honesto sobre limitações; recomendações datadas |
| `docs/auditorias/AUDITORIA_EXTERNA_EXECUTAVEL/` (18 arquivos) | 1.ª rodada de auditoria | Rasos (10–25 linhas cada) — forma > conteúdo |
| `docs/auditorias/AUDITORIA_EXTERNA_GLM/` (21 arquivos) | 2.ª rodada (modelo GLM) | Ainda mais rasos; sobrepostos; nomes quase idênticos |
| `docs/auditorias/AUDITORIA_INTERNA/` (11 + `externa/` 8) | 3.ª rodada (externa) | Os mais densos do conjunto; conteúdo útil e rastreável |
| `docs/auditorias/AUDITORIA_INTERNA/*.png` | 25 imagens | Capturas válidas; 21 modificadas e **não commitadas** |
| Este diretório (`docs/auditorias/AUDITORIA_2026_12/`) | 12 + índice | Consolidação 2026-12 |
| Decididos/aceitos (`DECISOES_PRODUTO.MD`) | 1 | Excelente registro de decisões D-01…D-21 |

Total: ~60 documentos, ~90 KB de texto — acima do razoável para o porte, com redundância severa entre os três ciclos de auditoria.

## 3. Constatações

### DOC-01 (Média) — Contagens de testes desatualizadas em todo lugar
| Fonte | Afirma | Realidade (2026-12-11) |
|---|---|---|
| `README.md` (§Desenvolvimento) | "225 testes unitários" | **266** |
| `docs/REGRESSAO.MD` (cabeçalho) | "264 testes unitários" | **266** |
| `docs/auditorias/AUDITORIA_EXTERNA_EXECUTAVEL/15_AUDIT_LIMITATIONS.MD` e afins | 136 unitários + 12 GUI | 266 + 15 |
| `docs/auditorias/AUDITORIA_INTERNA/RESOLUCAO_PENDENCIAS_2026_11.MD` (rodada 12) | "266 verdes; GUI 14/15" | GUI = **15** testes; **13** no filtro de CI |
| Arquitetura (`docs/ARQUITETURA.MD` §Testes) | "225 testes unitários + 16 GUI (16…)" | 266 + 15 |

Um leitor não consegue saber o estado real sem rodar a suíte. **Correção barata:** eliminar números absolutos dos docs (ou automatizar a contagem com um selo gerado no CI).

### DOC-02 (Média) — Três gerações de auditoria coexistindo sem índice nem status
Não há `docs/README.MD` explicando qual árvore é canônica. Um novo contribuidor lê `docs/auditorias/AUDITORIA_EXTERNA_GLM/06_SECURITY_AUDIT.MD` (3 parágrafos) e pode concluir que aquilo *é* a auditoria de segurança. Recomenda-se: (a) um `docs/README.MD` com a linha do tempo; (b) mover gerações antigas para `docs/auditorias/arquivo/` com aviso de "histórico, não normativa"; (c) manter `docs/auditorias/AUDITORIA_2026_12/` como referência vigente.

### DOC-03 (Média) — O snapshot `ingest-smartfinance.txt` descreve outra versão
O anexo (gerado por gitingest a partir do GitHub) reflete **3.4.0-era**: ainda cita `Temas`/`docs/audit` 3.4.x, não contém `PagamentoPessoalService` nem `APagarView` (Fase C/D-19, 12/2026) nem o restyle D-21. Usar o anexo para decisões leva a conclusões erradas (ex.: "2 camadas de tema", "sem A pagar"). **Qualquer auditoria séria deve partir do código-fonte local (este repositório), não do snapshot.** Esta auditoria fez exatamente isso; o snapshot foi usado apenas como mapa histórico.

### DOC-04 (Baixa) — Diagrama mermaid anexo: útil, porém incompleto e datado
O diagrama cobre Views→Services→Data corretamente, mas: (a) omite `PagamentoPessoal*` (D-19), `PagamentoCartaoRepository`, o vínculo `transacao_id` (o risco real) e os testes; (b) rótulos "Update Service" para `AtualizacaoService` etc. são genéricos. Recomenda-se regenerar após D-21 com `gitingest`/gitdiagram atual e adicionar o nó de vínculos transacionais.

### DOC-05 (Baixa) — README com claims que precisam de selo "verificado em"
- "inicialização praticamente instantânea" — plausível, não medido aqui;
- "banco … protegido pelas permissões do seu perfil" — verdadeiro mas incompleto (ver 03-SEGURANÇA);
- "quem já usava a versão 2.x mantém … sem migração manual" — coberto por teste (`Initialize_MigraBancoLegadoSemColunasNovas`) — **esta claim é verificável e deve ganhar link para o teste**;
- Seção "Status do projeto" não menciona as três auditorias recentes nem a dívida conhecida (órfãos FUNC-01 etc.).

### DOC-06 (Baixa) — Ausência de CHANGELOG e de guia do usuário final
Não há `CHANGELOG.md` (as release notes vivem no GitHub) nem manual do usuário (a "documentação" é técnica e voltada a devs). Para um app pessoal, um `CHANGELOG.md` derivado das tags (ou das seções "Rodada N" do `RESOLUCAO_PENDENCIAS_2026_11.MD`, que já é um changelog embrionário) resolveria.

### DOC-07 (Info) — Qualidade dos documentos mestres
- `docs/REGRESSAO.MD`: exemplar — sintoma → causa → guarda → reprodução; manter como modelo.
- `docs/ARQUITETURA.MD`: preciso; duas seções (README embutido em comentário? não) ok; desatualizado só nas contagens de teste e na data implícita.
- `docs/SECURITY.MD`: honesto; faltam os riscos residuais agora formalizados nesta série (ex.: hash no mesmo canal — está citado como "SF-047", manter).
- `DECISOES_PRODUTO.MD`: excelente ADR improvisado; considerar renomear/mover para `docs/adr/` se crescer.

### DOC-08 (Info) — Idioma e consistência
Documentação em pt-BR, código em pt-BR — coerente para o domínio brasileiro. Identificadores ingleses ocasionais (`DashboardView`, `MainWindow`) são convenção WPF aceita. Nenhuma quebra de codificação encontrada nos `.md` (lidos integralmente).

### DOC-09 (Info) — LICENSE e atribuição
MIT presente e coerente com "fonte aberta, distribuição permitida". `README` referencia releases e licença corretamente. `LICENSE` ok.

## 4. Verificação de claims do README vs. realidade

| Claim | Veredito |
|---|---|
| "Reescrita completa em C#/WPF (.NET 10)" | Verdadeiro |
| "FTS5 com prefixo sem acento" | Verdadeiro (testado) |
| "Atualização automática diária" | Verdadeiro (código + testes F5/F6) |
| "Backup diário automático, retenção 7" | Verdadeiro (`BackupService`, testado) |
| "225 testes unitários + 16 GUI" | **Falso hoje** (266 + 15) |
| "Testado no Windows 10; Windows 11 sem teste próprio" | Honesto; manter |
| Badge CI verde | Não verificável localmente; plausível |

## 5. Recomendações priorizadas

1. **[P1]** Corrigir contagens (README, ARQUITETURA, REGRESSAO) ou substituí-las por texto sem números ("suíte completa no CI").
2. **[P1]** `docs/README.MD` com mapa + status de cada geração de auditoria; arquivar as antigas com cabeçalho de obsolescência.
3. **[P2]** Apontar README para os testes que provam cada claim (migração, FTS, rollback).
4. **[P2]** `CHANGELOG.md` derivado das rodadas de auditoria (11/2026–12/2026).
5. **[P3]** Regenerar o diagrama mermaid pós-D-21 e adicionar nó de vínculos transacionais.
6. **[P3]** Guia de usuário de 1 página (primeiro uso, backup/restore, desinstalação preservando dados).

## 6. Conclusão

A documentação do Slinky Finance é **honesta, rastreável e incomumente rica em contexto de decisão** — e ao mesmo tempo **desatualizada em números e excessiva em camadas redundantes**. O custo de correção é baixo (horas) e o ganho, imediato: qualquer terceiro que chegue hoje sabe o que é verdade no código e o que é história.
