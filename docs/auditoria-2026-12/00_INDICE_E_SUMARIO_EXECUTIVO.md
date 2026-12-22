# Auditoria completa do Slinky Finance — Dezembro/2026

**Projeto:** Slinky Finance 3.6.0 (C# / WPF / .NET 10) — commit auditado `e1cadad` (`main`, 2026-12-10)
**Data:** 2026-12-11 · **Método:** leitura integral do código-fonte, build Release, execução das suítes de teste, inspeção de dependências e do processo de release; três verificações empíricas dedicadas (ver §4).
**Anexos de origem:** `ingest-smartfinance.txt` (snapshot desatualizado, 3.4.0-era — usado só como histórico) e diagrama mermaid (útil, porém incompleto — ver 01-ARQUITETURA §2).

## As 12 auditorias (+ documento 13: conciliação com as auditorias anteriores)

| # | Documento | Veredito (nota) | Principais achados |
|---|---|---|---|
| 01 | [Arquitetura](01_AUDITORIA_DE_ARQUITETURA.md) | 7,5/10 | Service locator estático; Views → `Database`; violação menor de camadas; vínculo `transacao_id` sem proteção (ARQ-01…08) |
| 02 | [Código](02_AUDITORIA_DE_CODIGO_QUALIDADE.md) | 7,5/10 | Duplicação (categorias, toggle de tipo), código morto, zero analyzers/editorconfig (COD-01…09) |
| 03 | [Segurança](03_AUDITORIA_DE_SEGURANCA.md) | 7,0/10 | Sem SQLi; banco/backup sem criptografia (aceito documentado); update sem assinatura (U1); token no curl (SEG-01…10) |
| 04 | [Banco de dados](04_AUDITORIA_DE_BANCO_DE_DADOS.md) | 6,5/10 | **BD-01: exclusão via tela órfã vínculos (confirmado)**; sem FKs lógicas; sem `user_version` (BD-01…09) |
| 05 | [Desempenho](05_AUDITORIA_DE_DESEMPENHO.md) | 8,0/10 | Adequado ao porte; N+1 inofensivo; SUM em memória; sem benchmarks contínuos (PERF-01…09) |
| 06 | [Testes e cobertura](06_AUDITORIA_DE_TESTES_E_COBERTURA.md) | 7,5/10 | 301/301 unit + 15 GUI (13 no CI) verdes; **cobertura não medida**; lacuna exata nos caminhos de órfão (TEST-01…08) |
| 07 | [Funcional](07_AUDITORIA_FUNCIONAL.md) | 7,0/10 | **FUNC-01 (alta)** órfão por exclusão; **FUNC-02** empréstimo c/ id inexistente cria movimentação fantasma; **FUNC-03** estorno vira "receita" (FUNC-01…08) |
| 08 | [Dependências](08_AUDITORIA_DE_DEPENDENCIAS.md) | 8,5/10 | Zero CVEs; 2 deps de runtime; falta lock file e Dependabot; patches de teste antigos (DEP-01…07) |
| 09 | [Infraestrutura e config](09_AUDITORIA_DE_INFRAESTRUTURA_E_CONFIGURACAO.md) | 6,5/10 | Release manual porém robusta; CI sem gates de qualidade; 21 PNGs não commitados; `financas.db` real no repo (INFRA-01…06) |
| 10 | [UI/UX](10_AUDITORIA_DE_UI_UX.md) | 7,5/10 | Acessibilidade e temas maduros; sem estados vazios, sem onboarding; "Limpar" estilizado como destrutivo (UX-01…12) |
| 11 | [Documentação](11_AUDITORIA_DE_DOCUMENTACAO.md) | 6,0/10 | Docs honestos porém desatualizados (contagens de teste erradas em 4 arquivos); 3 gerações de auditoria sobrepostas (DOC-01…09) |
| 12 | [Escalabilidade e manutenibilidade](12_AUDITORIA_DE_ESCALABILIDADE_E_MANUTENIBILIDADE.md) | 7,0/10 | Escala bem no porte-alvo; dívida concentrada e barata de pagar (~5–8 dias); risco = conhecimento em 1 pessoa (ESC-01…04) |
| 13 | [Conciliação das auditorias anteriores](13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md) | - | Matriz achado a achado (SF-001…SF-058, AUD-001…009, F1-F6): os 4 itens declarados resolvidos sem implementação foram **implementados e verificados em 2026-12-11**; o que permanece aberto está listado lá (instaladores fora do índice desde 2026-12-12 por decisão do usuário; purge de histórico não autorizado) |

**Média simples: 7,1/10** — projeto saudável, com um cluster de defeitos de integridade de dados que domina o risco real.

## Achados consolidados (cross-auditoria), por prioridade

### P1 — Corrigir antes de confiar em dados novos
| ID | Achado | Auditorias |
|---|---|---|
| FUNC-01 / BD-01 | ~~Excluir transação pela tela órfã vínculos~~ **CORRIGIDO 2026-12-11**: exclusão de movimentação vinculada recusada pela UI (`TransacaoService.ExcluirTransacao`); remoção só pelo fluxo de origem; FKs físicas v0→v1 (`PRAGMA user_version`, `foreign_key_check` gateando o commit, backup pré-migração); guarda `IntegridadeVinculoTests` | 01, 04, 06, 07, 10 |
| FUNC-02 / BD-02 | ~~EmprestimoService.Salvar com id inexistente cria movimentação fantasma~~ **CORRIGIDO 2026-12-11**: `ArgumentException` antes de qualquer escrita; teste dedicado | 04, 06, 07 |
| FUNC-03 / BD-03 | ~~Reduzir "parcelas já pagas" gera Entrada "Compras"~~ **CORRIGIDO 2026-12-11**: invariante "1 pagamento = 1 parcela"; estorno LIFO dos pagamentos reais; nunca vira receita (`IntegridadeVinculoTests`) | 04, 05, 07 |
| INFRA (higiene) | Commitar/descartar os 21 PNGs modificados; mover `financas.db` real para fora do repositório; remover `identifier.sqlite` | 09, 11 |

### P2 — Próximo ciclo
| ID | Achado | Auditorias |
|---|---|---|
| BD-08 | GUID cru como parâmetro em `CarteiraRepository` — **CORRIGIDO 2026-12-11** (`ToString()` normalizado + teste com GUID hexadecimal) | 04 |
| INFRA-07 | ~315 MB de instaladores (`setup/Output/*.exe`) rastreados no git apesar do `.gitignore` — **decidido em 2026-12-12**: removidos do índice (arquivos mantidos em disco); purge do histórico não autorizado | 09 |
| DOC-FALSO | Commit `7233e7b` declarava SF-041/051/055/056 "resolvidos" sem implementar; **corrigido em 2026-12-11**: implementados e testados; ~38 documentos receberam errata apontando para [13 - Conciliação](13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md) | 11, 13 |
| TEST-02 | Coletar cobertura no CI (coverlet) + publicar | 06, 12 |
| TEST-02 | Coletar cobertura no CI (coverlet) + publicar — ainda aberto | 06, 12 |
| DOC-01/02 | Corrigir contagens de testes — **CORRIGIDO 2026-12-11** (301/15; REGRESSAO/ARQUITETURA/README atualizados); `docs/README.md` + arquivar auditorias antigas — parcial | 11, 12 |
| INFRA/DEP | `packages.lock.json` + `RestoreLockedMode`; Dependabot; pin de actions por SHA; `.editorconfig` + analyzers | 08, 09, 02 |
| ARQ-02/03 | Remover `Database.*Id` das Views; mover transação de carteiras para o serviço | 01, 02 |
| DEP-01 | Atualizar Test.Sdk 18.0.0→18.13.0 e runner.visualstudio (avaliar 4.x) | 08 |
| UX-01/02 | Estados vazios nas listas; "Limpar" com estilo secundário | 10 |

### P3 — Backlog saudável
- SEG-03/04/06: sanitizar `versaoNova` no path de download; apagar instalador do %TEMP% após uso; token do GitHub fora da linha de comando.
- PERF-01/02: N+1 de carteiras; SUM em SQL para pagamentos.
- TEST-03/04: traits no lugar de filtro por nome; `DataTransacoesTests` de volta ao CI.
- COD-01/02/03: eliminar duplicações; constante de "7 dias".
- UX-04/05/06/07/08: mensagens contextuais, onboarding, atalhos, "Hoje/Ontem", tamanho real do instalador no diálogo.
- BD-04/06/07: CHECKs, índice em `cartao_pagamento(transacao_id)`, SUM em SQL.
- DOC-03/04/06: regenerar diagrama, CHANGELOG, guia do usuário.

## Verificação empírica executada nesta auditoria

Build Release **0 avisos / 0 erros**; `dotnet test`: **301/301** unitários, **15 GUI** (13 no CI) - unitários verdes em 2026-12-11/12; a suíte GUI completa (13/13) foi verde em 2026-12-12 com a sessão livre (na re-verificação anterior o console estava bloqueado por `LockApp` e 5 testes de input/pixels falharam por ambiente; após corrigir `Foco.Exigir` para não roubar a ativação do diálogo modal, 13/13 verdes). `dotnet list package --vulnerable --include-transitive`: **nenhuma vulnerabilidade**.

> **Atualização de 11/12/2026 (rev. 2):** após a publicação desta auditoria, todas as correções indicadas como pendentes foram implementadas e testadas — ver [13 - Conciliação](13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md) §2-§8. Build Release continua 0/0; unitários 301/301; migration v0→v1 cobre os caminhos de órfão (`MigrationTests`).

Quatro sondas foram escritas, executadas e **removidas** após o uso (arquivos temporários, não commitados):

1. `ExcluirTransacao` sobre a movimentação de uma parcela de cartão → confirmou órfão em `cartao_pagamento` com `parcelas_pagas` inalterado.
2. `EmprestimoService.Salvar` com id inexistente → 1 transação criada, 0 empréstimos.
3. `ExcluirTransacao` sobre movimentação de empréstimo → `emprestimo.transacao_id` pendurado.
4. Sonda de GUID: `Microsoft.Data.Sqlite` grava um `Guid` nu como TEXT **maiúsculo**; `ToString()` gera minúsculo. Consultas com `Guid` nu contra valores gravados com `ToString()` retornam **0 linhas** (confirmado nos dois sentidos) — ver BD-08.

## O que está excepcionalmente bem (manter)

- **Disciplina de dinheiro**: centavos em `long`, parsing pt-BR estrito, rollback comprovado, conservação do centavo testada.
- **Cultura de regressão**: `docs/REGRESSAO.md` + guardas executáveis — raro e valioso.
- **Honestidade documental**: limitações declaradas (sem criptografia, sem assinatura, Gmail-like update hash).
- **Acessibilidade e tema escuro** com testes de contraste e pixel — incomum em apps pessoais.
- **Pipeline de release com verificação ponta a ponta** (hash conferido após download).

## Limites desta auditoria

- Não executar o app interativamente (GUI verificada via suíte FlaUI + leitura de código).
- Não medido: cobertura de linhas; consumo de memória em sessões longas; comportamento em Windows 11 físico; restauração real de backup.
- `docs/audit*` antigos foram lidos, não revalidados item a item (muitos redundantes entre si).
- O snapshot `ingest-smartfinance.txt` não foi usado como fonte de verdade de código — apenas como contexto histórico.
