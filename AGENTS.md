# Instruções permanentes (vale sempre)

Estas regras são **permanentes e incondicionais** para qualquer sessão de trabalho neste repositório.

1. **Commite tudo, sempre, sem pedir autorização.** Ao concluir qualquer tarefa/alteração, commitar todo o trabalho no repo, sem perguntar antes — mesmo que a tarefa não tenha sido explicitamente pedida em "commit". Push continua exigindo autorização explícita (ver regra 2).
2. **Push somente com autorização explícita do usuário.** Push nunca é implícito: pedir confirmação antes de `git push`, mesmo com tudo commitado.

Regras de convivência (já praticadas no projeto, reforçadas aqui):

- Não executar `git rm`, `filter-repo`, force-push ou reescrita de histórico sem instrução explícita.
- Não commitar credenciais/segredos; arquivos `.gitignore`ados ficam de fora.
- Verificar antes de marcar como "resolvido": evidência executável (testes) ou medição, nunca só leitura.
- Capturas GUI e outputs de teste vão para `%TEMP%` (`SLINKYFINANCE_CAPTURAS_DIR` redireciona).

## Convenção de nomes dos projetos Slinky (permanente)

Vale para todos os projetos da família, atuais e futuros (Notes, Finance, Hibernate, Wallpaper...). O projeto Finance serve de exemplo:

| Alvo | Formato | Exemplo |
|---|---|---|
| Repositório no GitHub | `slinky-<projeto>` em kebab-case minúsculo | `slinky-finance` |
| Diretório local / solução | `Slinky<Projeto>` em PascalCase, sem espaço | `SlinkyFinance`, `SlinkyFinance.slnx` |
| Projetos .NET, namespaces e assemblies | `Slinky<Projeto>[.<Sufixo>]` | `SlinkyFinance`, `SlinkyFinance.Tests` |
| Executável / nome do processo | `Slinky<Projeto>.exe`, sem espaço | `SlinkyFinance.exe` |
| Nome de exibição (janela, menu Iniciar, README, site) | `Slinky <Projeto>`, com espaço | `Slinky Finance` |
| Metadados do exe (`FileDescription`/`ProductName`) | nome de exibição | `Slinky Finance` |
| Instalador | `Slinky<Projeto>-Setup-<versão>.exe` | `SlinkyFinance-Setup-3.7.0.exe` |
| Pasta de dados do usuário | `%APPDATA%\Slinky<Projeto>` | `%APPDATA%\SlinkyFinance` |
| Variáveis de ambiente | `SLINKY<PROJETO>_<CHAVE>` | `SLINKYFINANCE_DB_PATH` |

Regras:

- O nome de exibição tem espaço; diretório, projeto, namespace, executável, processo e paths NÃO têm.
- O slug `slinky-<projeto>` só aparece em URLs: nunca substituí-lo dentro de uma URL ao renomear.
- Identidade de instalação (AppId do Inno, GUID/Identity do MSIX) é imutável: renomear não pode quebrar upgrade.
- Renomear inclui metadados do exe, título e conteúdo das releases no GitHub, README, site e documentos atuais; documentos históricos seguem a política de cada projeto.
