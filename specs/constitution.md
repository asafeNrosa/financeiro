# Constituição — Financeiro 2027 (Ari & Asafe)

Regras que valem para **toda** funcionalidade do projeto. Cada item deve ser verificável: dá para responder "cumpriu" ou "não cumpriu".

## 1. Stack

- C-01. Back-end em **.NET 10** com **ASP.NET Core Web API**.
- C-02. Persistência com **Entity Framework Core** e **MariaDB**, usando o provedor `Microting.EntityFrameworkCore.MySql` (justificativa no D-16 do `plan.md`).
- C-03. Front-end em **Angular** (versão estável mais recente na data de início).
- C-04. Testes com **xUnit** no back-end.
- C-05. Nenhuma dependência nova (pacote NuGet ou npm) sem justificativa escrita na seção "Decisões" do `plan.md`.

## 2. Arquitetura

- C-06. O código do back-end é dividido em camadas: **API** (endpoints), **Aplicação** (serviços e casos de uso), **Domínio** (entidades e regras) e **Infraestrutura** (banco de dados).
- C-07. O endpoint **nunca acessa o banco diretamente**: sempre chama um serviço de aplicação.
- C-08. **Regra de negócio não fica no endpoint, no controller nem no front-end.** Ela vive no Domínio ou na Aplicação.
- C-09. **Saldos nunca são gravados.** Saldo de conta, saldo de cofrinho e os três valores do Dashboard (disponível, reservado, comprometido) são **calculados** a partir dos lançamentos, como na planilha de origem.
- C-10. Todo valor monetário usa `decimal` (back-end) e é armazenado com 2 casas decimais. É proibido usar `double` ou `float` para dinheiro.
- C-11. Moeda única: **real (BRL)**. Datas em UTC no banco e exibidas no fuso America/Sao_Paulo.
- C-12. Um lançamento já registrado só é alterado ou excluído por meio de uma operação explícita (editar ou excluir), nunca por efeito colateral de outra operação.
- C-28. O sistema é **multi-ano**: nenhum código, consulta ou teste pode assumir um ano fixo (como 2027). O ano é sempre um parâmetro.
- C-29. A primeira versão **não tem login**. Por isso o sistema só é publicado em ambiente privado (máquina local ou rede do casal), nunca aberto à internet sem autenticação.
- C-30. O "hoje" usado em alertas de vencimento vem de um **relógio injetável** (`IClock`), para que os testes controlem a data. Regras de negócio nunca leem o relógio do sistema; `CriadoEm` é só auditoria e é preenchido pela Infraestrutura ao gravar.

## 3. Qualidade

- C-13. **Toda regra de negócio tem teste unitário.**
- C-14. **Todo endpoint tem ao menos um teste de integração** de caminho feliz.
- C-15. Erro de validação retorna **400 com `ProblemDetails`**. Regra de negócio violada (por exemplo, saldo ficaria negativo) retorna **422**. Recurso inexistente retorna **404**.
- C-16. **Critério de aceite da `spec.md` vira teste.** Cada critério tem pelo menos um teste automatizado com o mesmo identificador no nome.
- C-17. **A planilha é o gabarito.** Com os mesmos dados de entrada (e cartões sem dias de fechamento e vencimento), os saldos e totais do sistema devem bater com os da planilha `Financeiro_2027_BI_v4.xlsx`, ao centavo.
- C-18. **Definição de pronto:** a aplicação compila sem erros e sem warnings, todos os testes passam e a aplicação roda sem erros.

## 4. Convenções

- - C-19. Nomes do **domínio de negócio** (entidades, campos, métodos de regra,
  testes) ficam em **português**, igual à spec. Nomes **técnicos** (padrões,
  infraestrutura, utilitários, como Guard, Handler, Repository, Clock) ficam
  em **inglês**. Textos para o usuário e mensagens de erro em português do Brasil.
- C-20. Commits pequenos, no formato `tipo: descrição` (por exemplo `feat: cria lançamento de saída`), um por tarefa do `tasks.md`.
- C-21. Cada tarefa é implementada **uma de cada vez**, sem alterar arquivos fora do escopo dela.
- C-22. O banco de dados evolui apenas por **migrations** versionadas.
- C-23. Nenhum dado real (saldos, salários, número de conta) vai para o repositório. Dados de exemplo são fictícios.
- C-31. **Senhas e strings de conexão nunca vão para o repositório.** Elas vêm de variável de ambiente ou de `dotnet user-secrets`; o repositório guarda no máximo um `appsettings.Example.json` sem a senha.

## 5. Governança

- C-24. Os artefatos têm ordem fixa: `constitution.md` → `spec.md` → `plan.md` → `tasks.md` → código.
- C-25. Se o código exigir algo que a especificação não prevê, **primeiro atualiza-se a `spec.md`** (ou o `plan.md`) e só depois o código.
- C-26. Mudanças nesta constituição são feitas por commit próprio, com o motivo descrito na mensagem.
- C-27. Dúvidas não resolvidas ficam registradas na seção "Pontos em aberto" da `spec.md` e **não** são decididas em silêncio pela implementação.
