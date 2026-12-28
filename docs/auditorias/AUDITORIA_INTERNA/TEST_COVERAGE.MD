# Cobertura de testes por componente — Slinky Finance

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


| Componente / funcionalidade | Testes existentes | Cobertura | Cenários ausentes | Recomendação |
|---|---|---|---|---|
| Parsing monetário (`ValorMonetario`) | 20 casos | Alta | Locale com `.` decimal (en-US em máquina de usuário) | Teste com cultura trocada |
| Registro de transações | 8 testes | Alta | Data no futuro/distante; carteira excluída em paralelo | Baixo risco |
| Edição/exclusão com meta | 6 testes | Alta | Meta deletada entre leitura e gravação (janela mínima) | Aceitável (app single-user) |
| Saldo/transferências de carteira | 7 testes | Alta | Transferência simultânea de duas instâncias | Documentado em REMAINING_ISSUES |
| Bootstrap/migrations do banco | 5 testes | Alta | Migrar banco da 2.x com FTS já criado e triggers antigos | Coberto parcialmente (teste de colunas) |
| Busca FTS5 | 6 testes | Média | Termo com aspas/operadores FTS (`NEAR(`) | Adicionar teste com operadores FTS |
| Cartão de crédito | 6 testes | Alta | Edição mudando nº de parcelas para baixo | Baixo risco |
| Empréstimos | 4 testes | Alta | — | — |
| Metas | 6 testes | Alta | Renomear meta (reflete na descrição de transações antigas? — não, por design) | Documentado |
| Exportadores CSV/TXT | 5 testes | Alta | Arquivo em uso/sem permissão (tratado na UI com IOException) | Teste de UI não aplicável |
| Temas (TemaManager) | 0 | Nula | Troca em runtime, persistência, detecção do sistema | NÃO EXECUTADO — requer UI |
| Diálogos (validação de formulário) | 0 | Nula | Campos vazios/inválidos na UI | NÃO EXECUTADO — requer UI |
| Janela principal/navegação | 0 | Nula | Renderização, foco, redimensionamento | NÃO EXECUTADO — requer UI |
| Logs/diagnóstico | 0 automatizados | Manual | Rotação de log (não implementada) | Ver REMAINING_ISSUES |
