# Financeiro (Ari & Asafe)
Projeto guiado por SDD. Artefatos em specs/: constitution.md, spec.md, plan.md, tasks.md.
- Implemente UMA tarefa do tasks.md por vez, só a que eu pedir.
- Respeite a constitution.md. Se algo faltar na spec ou no plan, pare e pergunte.
- Teste junto, com o ID do critério de aceite no nome (ex.: CA15_...).
- Não altere arquivos fora do escopo da tarefa.
- Ao final, liste os arquivos alterados e o requisito atendido.

## Fluxo de cada tarefa
1. Executar SOMENTE a tarefa pedida do `specs/tasks.md`.
2. Decisões que a spec ou o plano não cobrem: perguntar ou listar como suposição, nunca decidir em silêncio (C-25), e registrar no `plan.md` antes do código.
3. Segredos: nunca ler nem imprimir valores, nunca escrever senha em arquivo (C-31).
4. Não aplicar migration no banco `financeiro`, só no `financeiro_test`.
5. Ao final, rodar `dotnet build`, `dotnet test` e o guard grep do Domain, que não pode imprimir nada:
   `grep -rn "DateTime.Now\|DateTime.UtcNow\|DateOnly.FromDateTime" src/Financeiro.Domain`
6. Marcar a tarefa com ✔ (não ☑) no `tasks.md`.
7. NÃO fazer commit.
8. Relatório final com arquivos alterados, contagem de testes (Domain e Api), requisitos atendidos e suposições.
