# Segurança do Slinky Finance

## Estado atual

O Slinky Finance é um aplicativo desktop local com banco SQLite. O banco fica em:

```text
Windows: %APPDATA%\SlinkyFinance\financas.db
Linux:   $XDG_DATA_HOME/SlinkyFinance/financas.db
         (ou ~/.local/share/SlinkyFinance/financas.db)
```

O caminho pode ser sobrescrito por `SLINKYFINANCE_DB_PATH`. Sem ACL restritiva explícita na criação (ver [PENDENCIAS.MD](PENDENCIAS.MD)), o arquivo depende das permissões padrão do perfil do usuário no sistema operacional. **Nenhum dado financeiro sai da máquina** — não há telemetria nem sincronização. O único tráfego de rede é a verificação diária de atualização no `api.github.com`; a UI WPF, com consentimento do usuário, baixa o instalador da nova versão. A UI Avalonia apenas verifica a versão e abre a página de download no navegador, sem baixar nem executar instalador.

## Medidas aplicadas

- Consultas SQL 100% parametrizadas (`SqliteCommand` com `SqliteParameter`), sem concatenação de entrada do usuário.
- `PRAGMA foreign_keys = ON` preserva integridade referencial.
- `PRAGMA busy_timeout = 5000` evita falhas imediatas em concorrência local.
- `PRAGMA journal_mode = WAL` melhora leitura/escrita simultânea.
- `PRAGMA synchronous = NORMAL` equilibra segurança de gravação e desempenho.
- `PRAGMA secure_delete = ON` reduz sobra de dados apagados em páginas reutilizadas.
- Migrations versionadas (`PRAGMA user_version`) fazem backup prévio, validam `foreign_key_check` antes do commit e revertem em falha.
- Operações compostas (metas, atualização de transação, exclusão com reversão) rodam em transações SQL com rollback completo em falha.
- Busca textual via FTS5, sem varredura de aplicação.
- Preferências (tema) em `settings.json`; nenhum dado financeiro é escrito fora do banco.

## Limitações conhecidas

A versão JavaFX 2.x continha uma fundação de criptografia (AES-256-GCM com chave no Windows Credential Manager), porém não era invocada por nenhum fluxo — o banco nunca foi criptografado. A reescrita removeu esse código.

- **O banco não é criptografado em repouso.** Quem tiver acesso ao arquivo (por exemplo, acesso ao disco) lê os dados.
- Não há exportação de backup protegida por senha; exportar `.csv`/`.txt` ou copiar `financas.db` (com o app fechado) é o meio de cópia manual.

## Atualizações

- Checagem diária silenciosa em `https://api.github.com/repos/.../releases/latest` (HTTPS, sem envio de dados), em ambas as UIs.
- **UI WPF (instalador Inno Setup):** o instalador só é baixado e executado **com consentimento do usuário** e somente se o SHA-256 do instalador estiver publicado nas notas da release — o hash é conferido antes de executar. Sem hash ou em formato inesperado, o aplicativo recusa a instalação silenciosa e abre a página da release para download manual.
- A UI WPF não fecha às cegas ao iniciar a instalação: a janela de download tem dono (`Owner`) e botão **Cancelar** ligado ao download; o processo do instalador é monitorado (`AtualizacaoService.AguardarPartidaInstaladorAsync`): se terminar com erro, o app permanece aberto e avisa o usuário; se continuar em execução, o próprio instalador fecha/reabre o app (`CloseApplications`/`[Run]`). Instaladores antigos em `%TEMP%\SlinkyFinance-Update` são removidos antes de cada novo download.
- **UI Avalonia:** apenas verifica a release e abre a página de download; não há instalação automática.
- Risco residual documentado (SF-047): o hash reside no mesmo canal (GitHub) que o instalador — comprometimento da conta anularia a verificação.

## Backup

Snapshot diário automático em `PastaDados/backups` (`%APPDATA%\SlinkyFinance\backups` no Windows; `$XDG_DATA_HOME/SlinkyFinance/backups` ou `~/.local/share/SlinkyFinance/backups` no Linux; retenção de 7 cópias), usando a API de backup online do SQLite. O snapshot é consistente mesmo com o aplicativo aberto. Restauração manual: substituir `financas.db` por um snapshot com o aplicativo fechado.

### Restauração e WAL (SF-032)

O snapshot automático interno usa a API de backup online do SQLite e captura também o conteúdo do WAL — é o método recomendado. Se for copiar arquivos manualmente, **feche o aplicativo primeiro** e copie `financas.db`, `financas.db-wal` e `financas.db-shm` juntos; copiar apenas `financas.db` com o app aberto pode perder transações recentes.
