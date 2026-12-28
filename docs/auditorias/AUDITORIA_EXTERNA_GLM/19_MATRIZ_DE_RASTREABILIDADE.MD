# 19 — Matriz de rastreabilidade (GLM)

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


| Achado | Arquivos | Correção recomendada | Teste/Procedimento | Critério de aprovação |
|---|---|---|---|---|
| SF-052 | DataTransacoesTests.cs | commit por LostFocus/teclado determinístico | o próprio teste no CI | 2 execuções CI verdes |
| SF-053 | MainWindow.xaml.cs, AtualizacaoService.cs, .iss | decisão portátil vs. instalado (in-place ou migração) | roteiro de atualização portátil | conforme decisão |
| SF-054 | MainWindow.xaml.cs, AtualizacaoService.cs | aguardar instalador + reabrir/logar em falha | manual (recusar UAC) + log | app reaberto ou mensagem |
| SF-055 | MainWindow.xaml.cs (CriarJanelaBaixando) | Owner + cancelamento | UIA/manual | janela modal e cancelável |
| SF-056 | AtualizacaoService.cs, CapturaTests.cs | limpeza de pasta/destino configurável | verificação de pasta | sem acúmulo |
| (herdados) SF-040…051 | ver `docs/auditorias/AUDITORIA_EXTERNA_EXECUTAVEL/12_ISSUES_CATALOG.MD` | conforme TRIAGEM/DECISOES | suítes existentes + NT-* | conforme catálogo executável |
| F1/F2/F6 (funcionalidades) | CartaoCreditoService, EmprestimoService, AtualizacaoService | — | F1_*/F2_*/F6_* + GUI + capturas | verdes e visuais OK |
