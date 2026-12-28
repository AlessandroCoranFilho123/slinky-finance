# Pendências

1. **Validação gráfica em Linux real**
   - Falta executar o aplicativo Avalonia em desktop Linux (X11/Wayland) e verificar fontes, DPI, clipboard, `StorageProvider`, `gsettings`, permissões XDG e carregamento em runtime de `libe_sqlite3.so`.
   - Arquivos: `src/SlinkyFinance.Avalonia/`, `src/SlinkyFinance.Core/PlatformPaths.cs`, `src/SlinkyFinance.Core/Services/AtualizacaoService.cs`.

2. **Job Linux no GitHub Actions**
   - Falta executar o job `ubuntu-latest` no GitHub e confirmar build, testes Core/headless e publicação `linux-x64` com `libe_sqlite3.so`.
   - Arquivos: `.github/workflows/ci.yml`.

3. **Empacotamento Linux e atualização automática**
   - Faltam pacote (`.deb`/AppImage/Flatpak), `.desktop`, ícone Linux, script de release Linux e política de atualização própria; a UI Avalonia apenas verifica atualização e abre a página de download.
   - Arquivos: `src/SlinkyFinance.Avalonia/`, `src/SlinkyFinance.Core/Services/AtualizacaoService.cs`, `setup/`.

4. **Validação visual da UI Avalonia em desktop**
   - Falta conferir as telas e diálogos Avalonia nos dois temas em desktop real; os testes headless cobrem estrutura, recursos, temas e fluxos, mas não renderização pixel a pixel.
   - Arquivos: `src/SlinkyFinance.Avalonia/`, `tests/SlinkyFinance.Avalonia.Tests/`.

5. **Criptografia em repouso do banco**
   - Falta decidir e implementar criptografia do arquivo SQLite (SQLCipher ou criptografia por campo com chave via DPAPI/Credential Manager), considerando que a busca FTS5 indexa texto claro.
   - Arquivos: `src/SlinkyFinance.Core/Data/Database.cs`, `src/SlinkyFinance.Core/Data/TransacaoRepository.cs`.

6. **Exportação de backup protegida por senha**
   - Falta implementar backup exportável protegido por senha com derivação PBKDF2/Argon2id.
   - Arquivos: `src/SlinkyFinance.Core/Services/BackupService.cs`.

7. **Permissões restritivas do arquivo do banco na criação**
   - Falta aplicar permissões/ACL restritivas ao criar o arquivo do banco.
   - Arquivos: `src/SlinkyFinance.Core/Data/Database.cs`, `src/SlinkyFinance.Core/PlatformPaths.cs`.

8. **Saneamento de logs**
   - Falta garantir que o log de erros não registre valores financeiros, comentários ou identificadores sensíveis.
   - Arquivos: `src/SlinkyFinance.Core/LogArquivo.cs`, `src/SlinkyFinance.Core/Data/Database.cs`.

9. **Validação em Windows 11**
   - Falta validar o aplicativo em execução real no Windows 11; o desenvolvimento e os testes locais usam Windows 10.
   - Arquivos: `src/SlinkyFinance/`, `src/SlinkyFinance.Avalonia/`, `.github/workflows/ci.yml`.
