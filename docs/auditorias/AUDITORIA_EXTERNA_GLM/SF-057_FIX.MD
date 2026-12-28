# SF-057 — Correção aplicada: peer de automação no SeletorData

> **Errata (2026-12-11):** documento historico, preservado como registro. Commit `7233e7b` e parte dos textos de triagem/GLM declaravam como resolvidos os itens SF-041/046/048/051/054/055/056 (e derivados), mas a implementacao nao existia no codigo; ela entrou de verdade em 2026-12-11, junto com as correcoes de integridade (migracao FK v0->v1, vinculo transacao<->origem, estorno de parcelas). O estado atual de cada achado citado aqui esta em `docs/auditorias/AUDITORIA_2026_12/13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.MD`; testes: 301 unitarios + 15 GUI (13 no CI). Nada neste arquivo deve ser lido como "estado atual" sem checar a conciliacao.


A correção do SF-057 é uma linha: `OnCreateAutomationPeer` no `SeletorData.xaml.cs` retornando `FrameworkElementAutomationPeer`. Aplicada abaixo junto com a simplificação do teste.

```csharp
protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer()
    => new System.Windows.Automation.Peers.FrameworkElementAutomationPeer(this);
```
