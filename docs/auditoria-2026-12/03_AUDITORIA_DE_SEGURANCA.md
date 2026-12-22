# 03 — Auditoria de Segurança

> **Atualizacao (2026-12-11):** documento historico, preservado como registro da auditoria de 10-11/12. As correcoes indicadas como pendentes aqui foram implementadas e testadas em 2026-12-11 (ver `13_CONCILIACAO_DAS_AUDITORIAS_ANTERIORES.md` e `docs/auditoria/DECISOES_PRODUTO.md`, rodada 13). Onde texto e realidade divergirem, vale a conciliacao (13) e o codigo.


**Projeto:** Slinky Finance 3.6.0 — commit `e1cadad` · **Data:** 2026-12-11
**Escopo:** aplicação WPF + banco SQLite local + auto-atualização via GitHub Releases + instalador Inno Setup + script de release.
**Modelo de ameaça:** usuário único, máquina pessoal Windows 10/11; adversário relevante = malware/outro usuário com acesso ao disco ou à rede local; **fora de escopo** = usuário malicioso remoto (não há servidor), supply-chain do GitHub (tratada no limite do verificável).

---

## 1. Veredito

**Postura defensiva honesta e acima da média para um app pessoal** — sem SQL injection (parametrização total verificada), sem execução de SQL dinâmico com entrada do usuário, sem segredos no repositório, sem telemetria, atualização com verificação de hash. As lacunas reais são as **declaradas pelo próprio projeto** (banco sem criptografia em repouso; instalador não assinado; hash de atualização no mesmo canal que o binário) e duas **não declaradas** (vazamento de dados em cópias de backup sem proteção adicional e o integrador CSV, bem mitigado mas não em 100% dos vetores).

**Risco residual: moderado e conhecido; compatível com o threat model declarado.** **Nota: 7,0/10.**

## 2. Superfície de ataque e o que foi verificado

| Superfície | Verificação | Resultado |
|---|---|---|
| SQL (repositories) | Leitura de 100% das queries | 100% parametrizadas (`SqliteParameter`); dinâmico apenas com constantes internas (`RepositoryBase.cs:38-43`) |
| Busca FTS5 | Construção da query (`TransacaoRepository.CriarConsultaFts`) | Entrada do usuário reduzida a `[a-z0-9 ]` + `*` + ` AND ` — **não há injeção FTS** |
| CSV export | `TransacaoCsvExporter.Escapar` | Prefixa `'` quando começa com `= + - @ TAB` — mitiga fórmula no Excel (SF-020) |
| INI/config | `settings.json` (só tema) | Sem dado sensível |
| Rede | `AtualizacaoService` | Uma URL HTTPS (`api.github.com`), GET, sem dados do usuário; download do instalador da própria release |
| Processo elevado | `app.manifest` `asInvoker` | Não pede admin; instalador por máquina (`{autopf}`) requer elevação só na instalação |
| IPC | Mutex `Local\SlinkyFinance.SingleInstance` | Escopo de sessão local; sem pipe nomeado exposto |
| Segredos no repo | `git grep` por padrões (`password|secret|token|api_key`) | Nada além de referência a `git credential fill` no script de release (não commitada) |
| Dependências | `dotnet list package --vulnerable --include-transitive` | **Nenhuma vulnerabilidade conhecida** |
| Binário | Assinatura Authenticode | **Inexistente** (decisão U1 documentada) — SmartScreen avisará |

## 3. Constatações

### SEG-01 (Média — aceita e documentada) — Banco e backups em claro no disco
`%APPDATA%\SlinkyFinance\financas.db` e as cópias em `backups\financas-*.db` (retenção 7) são SQLite comum, legíveis por qualquer processo com acesso ao perfil do usuário (outro usuário admin, backup de terceiros, ransomware, acesso físico sem criptografia de disco). O projeto **declara** essa limitação (`docs/SECURITY.md`) e desistiu da fundação de criptografia da 2.x (código morto removido) sem substituta. O texto do próprio SECURITY.md lista SQLCipher/DPAPI como "próximos passos".
**Recomendação (não urgente, dado o threat model):** ao menos (a) mover os backups para pasta com ACL restrita explícita (`(Get-Acl).SetAccessRule` removendo `Users`/`Everyone`) e (b) oferecer exportação/backup com senha (AES + PBKDF2/Argon2id) como opt-in. Custo médio, valor alto para o cenário "notebook roubado".

### SEG-02 (Média — aceita e documentada) — Cadeia de atualização sem assinatura
- O hash SHA-256 do instalador é publicado **nas notas da mesma release** que hospeda o binário (`AtualizacaoService.ExtrairHashSetup`). Quem comprometar a conta/o repositório troca ambos — o hash não é uma raiz de confiança independente.
- Mitigações presentes: HTTPS, repositório fixo, recusa de instalar sem hash (`MainWindow.OferecerAtualizacao`), `VerificarIntegridade` antes de executar (`AtualizacaoService.cs:127-134`).
- **Sem assinatura Authenticode** (U1: decisão econômica do usuário, documentada).
**Recomendação:** quando viável, assinar exe+instalador (OV/EV) e verificar a assinatura no código antes de executar (`WinVerifyTrust`), ou pelo menos fixar o hash esperado em um canal separado (ex.: arquivo `SHA256SUMS` assinado com GPG no repo). Documentar no `SECURITY.md` que o modelo assume integridade do GitHub como perímetro.

### SEG-03 (Baixa) — Nome do arquivo de download derivado de `tag_name`
`BaixarInstaladorAsync` monta `SlinkyFinance-Setup-{versaoNova}.exe` em `%TEMP%\SlinkyFinance-Update`. Tags com `/` são legais no GitHub; o resultado seria um caminho com subpasta inexistente → exceção tratada como falha de download (seguro, mas quebra a atualização para tags não-semver). **Correção trivial:** `Path.GetFileName` no nome final ou whitelist `^\d+\.\d+\.\d+$` em `versaoNova`.

### SEG-04 (Baixa) — Instalador residual em `%TEMP%`
`%TEMP%\SlinkyFinance-Update\SlinkyFinance-Setup-*.exe` nunca é removido após o uso. Instaladores antigos acumulam (e continuam executáveis por qualquer processo do usuário). **Correção:** `File.Delete` após `InstalarAtualizacao` disparar (o processo do instalador já copiou o necessário) ou limpeza na próxima execução.

### SEG-05 (Baixa) — Logs com caminhos absolutos
`erro.log` registra exceções completas (`App.RegistrarLog`), incluindo caminhos de perfil (`C:\Users\<nome>\...`). Não há dados financeiros nos logs hoje (exceções são de validação), mas não há garantia estrutural — uma futura exceção de repositório pode incluir SQL/valores. **Recomendação:** sanitizar (remover `Environment.GetFolderPath(UserProfile)` do texto) ou truncar stack traces em builds Release.

### SEG-06 (Baixa) — Token do GitHub exposto em linha de comando do `curl`
`setup/Publicar.ps1:134-148` passa o token em `-H "Authorization: token $token"` — visível na lista de processos para outros processos do mesmo usuário durante o release (não para outros usuários locais). Mitigar: `curl -H @arquivo-de-header` ou `--config` com arquivo temporário com ACL restrita, ou usar `gh release create`.

### SEG-07 (Info) — `SLINKYFINANCE_DB_PATH`
Variável de ambiente redireciona o banco; documentada para dev/teste. Um processo que controle o ambiente antes do launch redirecionaria dados — vetor improvável no uso pessoal; registrar como conhecido e limitar o valor a caminho local absoluto (já é `GetFullPath`).

### SEG-08 (Info) — Permissões do banco
O arquivo é criado com ACLs herdadas do perfil (adequado por padrão no Windows). Não há `icacls` explícito. Mesma recomendação do SEG-01-(a).

### SEG-09 (Info) — Export CSV/TXT sem proteção
Exportações são texto puro sem criptografia nem aviso. Comportamento correto para o propósito, mas o usuário não é avisado de que o arquivo contém todos os dados financeiros. Sugestão: mensagem pós-exportação ("o arquivo contém seus dados — guarde com cuidado").

### SEG-10 (Info — positivo) — O que está bem
- Zero telemetria; única chamada de rede é o check de versão (1×/dia, falha silenciosa).
- Mutex de instância única evita split-brain no SQLite.
- `busy_timeout=5000` + WAL ⇒ sem corrupção por concorrência casual.
- CSV com injeção de fórmula mitigada (SF-020 testado).
- Sem `unsafe`, sem P/Invoke além de DWM/user32 de título de janela.
- Sem `eval` de conteúdo externo; `settings.json` desserializado com `System.Text.Json` em DTO fechado.

## 4. Vetores analisados e descartados

| Vetor | Por que não se aplica / como está mitigado |
|---|---|
| Injeção SQL via busca | FTS parametrizado + sanitização de tokens |
| XSS | App desktop WPF; nenhum HTML renderizado |
| Desserialização insegura | Só `System.Text.Json` com tipos concretos; sem `BinaryFormatter` |
| DLL hijacking | `SelfContained` + instalação em Program Files (com elevação); `asInvoker` |
| Path traversal no export | `SaveFileDialog` controlado pelo usuário |
| Roubo de sessão/token | Não há autenticação no app |
| CSRF/SSRF | Sem navegador embutido nem requisições a URLs do usuário |

## 5. Recomendações priorizadas

1. **[P1]** Documentar no `SECURITY.md` o modelo de atualização (hash no mesmo canal) como risco aceito, com a decisão U1 referenciada — hoje o documento menciona, mas não rotula como residual.
2. **[P2]** Sanitizar `versaoNova` antes de montar o caminho de download (SEG-03); deletar instalador após uso (SEG-04).
3. **[P2]** Criptografia opcional do banco ou ao menos dos backups (SEG-01) — maior impacto real de segurança do produto hoje.
4. **[P3]** Token fora da linha de comando no `Publicar.ps1` (SEG-06); ACL explícita na pasta de backups (SEG-01a).
5. **[P3]** Sanitização de caminhos no `erro.log` (SEG-05).
6. **[P3]** Aviso pós-exportação CSV/TXT (SEG-09).

## 6. Conclusão

Nenhum achado permite execução remota de código, exfiltração remota ou perda de dados por falha do aplicativo. Os riscos concentram-se em **repouso sem criptografia** e **cadeia de atualização sem assinatura** — ambos conscientes, documentados e coerentes com o contexto (app pessoal, sem dinheiro real movimentado). A base é sólida; as recomendações P2/P3 são baratas e fecham as arestas.
