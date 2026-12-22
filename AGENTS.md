# Instruções permanentes (vale sempre)

Estas regras são **permanentes e incondicionais** para qualquer sessão de trabalho neste repositório.

1. **Commite tudo, sempre, sem pedir autorização.** Ao concluir qualquer tarefa/alteração, commitar todo o trabalho no repo, sem perguntar antes — mesmo que a tarefa não tenha sido explicitamente pedida em "commit". Push continua exigindo autorização explícita (ver regra 2).
2. **Push somente com autorização explícita do usuário.** Push nunca é implícito: pedir confirmação antes de `git push`, mesmo com tudo commitado.

Regras de convivência (já praticadas no projeto, reforçadas aqui):

- Não executar `git rm`, `filter-repo`, force-push ou reescrita de histórico sem instrução explícita.
- Não commitar credenciais/segredos; arquivos `.gitignore`ados ficam de fora.
- Verificar antes de marcar como "resolvido": evidência executável (testes) ou medição, nunca só leitura.
- Capturas GUI e outputs de teste vão para `%TEMP%` (`SLINKYFINANCE_CAPTURAS_DIR` redireciona).
