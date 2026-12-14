# Tarefas — Financeiro (Ari & Asafe)

> Cada tarefa é **pequena, ordenada, verificável sozinha** e ligada a um requisito da `spec.md`.
> Execute **uma por vez**, na ordem. Não comece uma tarefa antes das que ela depende.
> "Origem" aponta para a spec (RF, RN, B, CA) ou para a constituição (C) e o plano (D).

## Como implementar cada tarefa

Para cada tarefa, use um prompt que peça **apenas aquela tarefa**, incluindo no contexto a `constitution.md` e a seção "Decisões" do `plan.md`:

```
Contexto: constitution.md e a seção "Decisões" do plan.md (anexados).
Implemente SOMENTE a tarefa T-XX: <texto da tarefa>.
Requisitos: <origem na spec>. Critério de pronto: <concluída quando>.
Regras: não altere arquivos fora do escopo, escreva o teste junto (nome começando
pelo identificador do critério de aceite) e, ao final, liste os arquivos alterados
e o requisito atendido.
```

Ao terminar cada tarefa: compila sem erros e sem warnings, todos os testes passam (C-18), um commit no formato `tipo: descrição` (C-20) e marcar a tarefa como concluída na coluna "Status".

## Fase 0 — Fundação

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-01 | Criar a solution com os 4 projetos de código e os 2 de teste, com as referências entre eles, e o `appsettings.Example.json` (sem senha) na API | D-02, C-06, C-31 | — | `dotnet build` passa sem erros e sem warnings, e o projeto Domain não tem nenhuma `ProjectReference` | ✔ |
| T-02 | Criar `IClock` (fuso America/Sao_Paulo) e `FakeClock` para testes | C-30, D-13 | T-01 | Teste unitário mostra que `FakeClock` devolve a data configurada | ✔ |
| T-03 | Configurar a API com tratamento global de erros em `ProblemDetails` (400, 404, 422) e endpoint `GET /api/saude` | C-15, D-19 | T-01 | Teste de integração: `/api/saude` devolve 200; uma exceção de validação devolve 400 com `ProblemDetails` | ✔ |

## Fase 1 — Regras do Domínio (sem banco, sem HTTP)

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-04 | Criar enums e entidades do Domínio (`Pessoa`, `FormaPagamento`, `Saida`, `Entrada`, `DepositoCofrinho`, `Transferencia`, `Cofrinho`, `Cartao`, `SerieSaida`) com validação de valor maior que zero | D-06, D-07, B-03, C-10 | T-01 | Teste unitário: valor zero ou negativo é recusado; valores usam `decimal` | ✔ |
| T-05 | `ResponsavelResolver`: descobrir o responsável pela forma de pagamento | RN-01, CA-04 | T-04 | Testes: "PIX Asafe" → Asafe; "A definir", Boleto e Dinheiro → sem responsável | ✔ |
| T-06 | `SaldoCofrinhoCalculator` com percentual da meta | RN-06, RN-07 | T-04 | Teste: saldo = inicial + depósitos − saídas; meta 0 → percentual 0 | ✔ |
| T-07 | `SaldoContaCalculator` (entradas, saídas, depósitos, transferências, faturas por vencimento) | RN-02, RN-03, RN-05, CA-01, CA-03 | T-04, T-05 | Testes CA-01 e CA-03 passam; total do casal não muda em depósito e transferência | ✔ |
| T-08 | Saída paga com cofrinho não altera contas; cofrinho compartilhado usa a pessoa informada | RN-04, RN-20, CA-02 | T-06, T-07 | Teste CA-02 passa | ✔ |
| T-09 | `FaturaCalculator`: fatura de referência e data de vencimento de uma compra no crédito | RN-08, B-11, PA-10, CA-15 a CA-18 | T-04 | Testes CA-15, CA-16, CA-17 e CA-18 passam | ✔ |
| T-10 | `FaturaCalculator`: modo de compatibilidade para cartão sem dias | RN-08, D-10, C-17 | T-09 | Teste: cartão sem dias → vencimento = data da compra | ✔ |
| T-11 | `GeradorDeSeries`: gerar saídas de recorrente e parcelada, inclusive em anos seguintes | RF-07, B-02, CA-05, CA-27 | T-04 | Testes CA-05 e CA-27 passam | ✔ |
| T-12 | `SaldoGuard`: bloquear saída, depósito e transferência que deixariam a origem negativa, com as exceções de crédito e série | RN-19, PA-09, CA-21 a CA-23 | T-07, T-06 | Testes CA-21, CA-22 e CA-23 passam | ✔ |
| T-13 | `AlertaCalculator`: vencida (vermelho), vence em 3 dias (amarelo) e saldo negativo | RN-17, PA-11, CA-19 | T-02, T-07 | Teste CA-19 com `FakeClock`; conta que vence hoje e em até 3 dias vira amarelo | ✔ |
| T-14 | `ComprometidoCalculator`: financiamento, renegociações e faturas após a posição escolhida, em qualquer ano | RN-11, CA-06 | T-07, T-09 | Teste CA-06 passa (R$ 3.531,36 das 6 parcelas da moto) | ✔ |
| T-15 | `PainelCalculator`: Disponível, Reservado, Patrimônio, Saldo livre | RN-09, RN-10, RN-12, RN-13, CA-07, CA-08 | T-07, T-06, T-14 | Testes CA-07 e CA-08 passam | ✔ |

## Fase 2 — Persistência

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-16 | Adicionar o pacote `Microting.EntityFrameworkCore.MySql` (versão `10.0.x`), criar o `DbContext`, os mapeamentos, `decimal(18,2)`, índices e a primeira migration, preenchendo `CriadoEm` ao gravar (e removendo `DateTime.UtcNow` das entidades), lendo a string de conexão de variável de ambiente ou `user-secrets` | D-16, D-20, C-05, C-22, C-31, seção 4 do plano | T-04, T-11 | `dotnet ef database update` cria as tabelas no banco `financeiro` do MariaDB, sem senha escrita em nenhum arquivo do repositório | ✔ |
| T-17 | Repositórios (interfaces na Aplicação, implementação na Infraestrutura) e fábrica de testes de integração que recria o banco `financeiro_test` | C-07, D-02, seção 6 do plano | T-16 | Teste de integração no MariaDB: gravar e ler uma `Saida`, uma `Entrada` e um `Cofrinho`, com valores de centavos preservados | ✔ |

## Fase 3 — Cadastros

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-18 | Categorias: carga inicial (13 categorias) e endpoints de listar, criar, renomear e desativar | RF-01, B-05 | T-17, T-03 | Testes de integração dos 4 endpoints; categoria desativada não aparece para novo lançamento | ✔ |
| T-19 | Configuração: ano inicial e saldo inicial das contas, informados uma única vez | RF-04, RN-21 | T-17, T-03 | Teste: segundo `PUT` de saldo inicial em ano diferente do inicial é recusado com 422 | ✔ |
| T-20 | Cofrinhos: criar, editar, desativar e excluir, com os 8 iniciais | RF-03, B-04, CA-11 | T-17, T-06 | Teste CA-11 passa; endpoint de saldo devolve saldo e percentual | ✔ |
| T-21 | Cartões: criar e editar com dia de fechamento e vencimento (1 a 31) | RF-05, H-15 | T-17, T-09 | Teste: dia 0 ou 32 é recusado com 400; cartão sem dias é aceito | ✔ |

## Fase 4 — Movimentos

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-22 | Entradas: criar, listar, editar e excluir (sem recorrência) | RF-09, RN-14 | T-17, T-03 | Testes de integração dos 4 endpoints; valor zero retorna 400 | ✔ |
| T-23 | Saídas únicas: criar e listar, com `SaldoGuard` e cálculo da fatura quando a forma é crédito | RF-06, RN-19, RN-08, CA-10, CA-21 | T-12, T-09, T-17 | Testes CA-10 e CA-21; compra no crédito grava `FaturaReferencia` e `FaturaVencimento`; saída com cofrinho compartilhado sem pessoa retorna 400 (o serviço usa `Saida.CriarPagaComCofrinho`) | ✔ |
| T-24 | Saídas por série: criar recorrente e parcelada exigindo data de vencimento | RF-07, RF-08, CA-05, CA-20 | T-11, T-23 | Testes CA-05 e CA-20 passam pela API; as saídas geradas têm o `SerieId` da série já gravada (nunca 0) | ✔ |
| T-25 | Editar e excluir saída (única ou de série), com escopo "só esta" ou "esta e as próximas" nas séries | RF-12, B-06 | T-24 | Teste: excluir "esta e as próximas" remove as parcelas seguintes e mantém as anteriores; editar saída única passa de novo pelo `SaldoGuard`, sem contar a própria saída duas vezes (a versão antiga sai do cálculo); excluir nunca é bloqueado | ✔ |
| T-26 | Marcar conta fixa como paga | RF-08, RN-17, B-12, CA-19, CA-28 | T-24, T-13 | Testes: CA-28 devolve 422; ao pagar, o alerta vermelho some; no teste CA19, a marcação de paga por reflexão é substituída pelo método real de marcar como paga | ✔ |
| T-27 | Depósito em cofrinho, com conta de origem obrigatória no compartilhado | RF-10, RF-13, RN-20, CA-01, CA-26 | T-12, T-20 | Testes CA-01 e CA-26 passam pela API; editar e excluir depósito, com revalidação do saldo na edição | ✔ |
| T-28 | Transferências entre Ari e Asafe | RF-11, RN-05, B-07, CA-03 | T-12, T-17 | Teste CA-03 e teste de transferência para a mesma pessoa (recusada); editar e excluir transferência, com revalidação do saldo na edição | ✔ |
| T-29 | Faturas: listar por cartão e mês, e marcar fatura como paga | RF-18, D-11, PA-12 | T-23, T-21 | Teste: fatura mostra total, fechamento e vencimento; pagar tira o alerta, mas não muda o saldo | ✔ |

## Fase 5 — Painel e alertas

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-30 | `GET /painel`: os 7 indicadores, com ano, mês e posição dos saldos | RF-15, RF-16, D-15 | T-15, T-23 | Teste de integração confere os 7 valores com dados fictícios conhecidos | ✔ |
| T-31 | Filtros de responsável, categoria, forma e cartão no painel | RF-16, RN-16, CA-04, CA-14 | T-30 | Testes CA-04 e CA-14 passam pela API | ✔ |
| T-32 | Séries dos 7 gráficos no painel | RF-17, H-12 | T-30 | Teste: cada série tem 12 pontos mensais e valores batem com os lançamentos | ✔ |
| T-33 | `GET /painel/detalhamento` por item, com "Demais itens" acima de 14 | RN-15, CA-09 | T-31 | Teste CA-09 passa; teste com 16 itens agrupa 2 em "Demais itens" | ✔ |
| T-34 | `GET /alertas` | RF-19, RN-17, RN-19 | T-13, T-26 | Teste de integração com `FakeClock`: devolve vencida, vence em breve e saldo negativo | ✔ |

## Fase 6 — Virada de ano

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-35 | `POST /anos/{ano}/virar`: estender recorrentes ativas ao novo ano e manter parcelas | RF-20, RN-18, CA-24 | T-24 | Teste CA-24 passa (Internet o ano todo, Mecânica até março, saldos finais viram iniciais); séries recorrentes pagas com cofrinho (D-34) também são estendidas, passando o cofrinho ao `GeradorDeSeries` | ✔ |
| T-36 | Idempotência da virada de ano | B-14, CA-25 | T-35 | Teste CA-25 passa: repetir a chamada não duplica nada | ✔ |

## Fase 7 — Importação da planilha

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-37 | Importar `.xlsx` (saldos iniciais, cofrinhos, entradas e saídas) com ClosedXML e relatório | RF-21, D-17, B-09 | T-24, T-22, T-20 | Teste com planilha fictícia: relatório lista importadas e ignoradas, com o motivo | ✔ |
| T-38 | Importação sem duplicar, com chave de origem | B-10, CA-13 | T-37 | Teste CA-13 passa | ✔ |
| T-39 | Gabarito: importar a planilha de exemplo e comparar saldos e Comprometido | C-17, CA-12 | T-38, T-30 | Teste CA-12 passa, ao centavo | ✔ |

## Fase 8 — Front-end (Angular)

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-40 | Criar o projeto Angular com layout, menu e identidade visual (azul petróleo, azul médio, verde e cinza claro) | D-18, C-03 | T-03 | `ng build` passa; a tela inicial abre e chama `/api/saude` | ✔ |
| T-41 | Telas de cadastros: categorias, cofrinhos, cartões e saldo inicial | RF-01, RF-03, RF-04, RF-05 | T-40, T-18 a T-21 | Cadastrar e editar um cartão com fechamento e vencimento pela tela | ✔ |
| T-42 | Tela de lançamento rápido: saída, entrada, depósito e transferência, mostrando erros 400 e 422 em português | RF-06 a RF-11, H-02 | T-40, T-22 a T-28 | Lançar uma saída pela tela em menos de 30 segundos; saldo negativo mostra a mensagem do servidor | ✔ |
| T-42a | Lista de lançamentos por mês, com editar e excluir saídas, entradas, depósitos e transferências; nas séries, escolher "só esta" ou "esta e as próximas" | RF-12, B-06, RN-14 | T-42, T-25, T-27, T-28 | Editar a categoria e o valor de uma saída pela tela; excluir "esta e as próximas" de uma série remove as seguintes e mantém as anteriores; erros 400 e 422 aparecem em português | ✔ |
| T-43 | Tela de contas fixas e faturas, com alerta vermelho e amarelo e botão "marcar como paga" | RF-08, RF-18, RF-19, RN-17 | T-42, T-26, T-29, T-34 | Conta vencida aparece em vermelho; ao pagar, o alerta some | ✔ |
| T-44 | Painel: indicadores (disponível, reservado, comprometido, patrimônio, saldo livre, entradas, saídas) e filtros | RF-15, RF-16, H-10, H-11 | T-40, T-31 | Mudar um filtro recarrega os 7 valores vindos da API | ✔ |
| T-45 | Painel: os 7 gráficos com Chart.js e valores em reais | RF-17, H-12 | T-44, T-32 | Os 7 gráficos aparecem e mostram os dados da API | ✔ |
| T-46 | Painel: detalhamento por item (gráfico e tabela com valor e %) | RF-17, H-13, CA-09 | T-44, T-33 | Filtrar Veículos mostra Mecânica carro com R$ 788,50 em janeiro, com os dados do CA-09 | ✔ |
| T-47 | Telas de "Virar o ano" e de importação da planilha | RF-20, RF-21 | T-40, T-36, T-38 | Importar a planilha de exemplo pela tela mostra o relatório | ✔ |
| T-48 | Layout responsivo para celular | seção 8 da spec | T-42, T-44 | As telas de lançamento e do painel funcionam em 390 px de largura | ✔ |

## Fase 9 — Fechamento

| ID | Tarefa | Origem | Depende de | Concluída quando | Status |
|---|---|---|---|---|---|
| T-49 | Conferir que todos os critérios CA-01 a CA-29 têm teste com o identificador no nome | C-16 | T-39 | Script ou checklist lista os 29 critérios, cada um com ao menos um teste passando | ✔ |
| T-49a | Robustez: valor acima do máximo e JSON com tipo errado devolvem 400 (não 500); as telas preservam a confirmação do envio mesmo se a pessoa tentar sair durante a gravação | C-15, C-10, D-19, D-29 | T-49 | Teste: valor acima do máximo devolve 400 com ProblemDetails em qualquer ambiente; JSON com tipo errado devolve 400 também em Development; no front, sair de Lançar, Contas e faturas, Cadastros, Virar o ano ou Importar durante um envio é bloqueado como em Lançamentos | ✔ |
| T-49b | Reativar categoria e cofrinho: endpoints e botão "Reativar" nas telas de cadastros | RF-01, RF-03, B-04, B-05, CA-30 | T-49a | Teste CA-30 passa pela API e pela tela: reativar devolve a categoria ou o cofrinho à lista de novos lançamentos, sem mudar nenhum saldo; reativar de novo não dá erro | ✔ |
| T-50 | README com como rodar (criar os bancos no MariaDB, API, Angular), aviso de que não há login e do uso só em rede privada, e as seções "O que foi implementado" e "Neste processo eu aprendi". **Notas a incluir**: lançamento importado e depois excluído pelo app volta a ser criado se a planilha for importada de novo (D-53) | C-29, C-18 | T-49, T-49b | Outra pessoa consegue subir o sistema só pelo README; build sem warnings e todos os testes passando | ✔ |
| T-50a | Mostrar o saldo atual e o percentual da meta de cada cofrinho na lista de cofrinhos | RF-03, H-05, RN-06, RN-07 | T-50, T-41 | A lista de Cadastros, aba Cofrinhos, mostra o saldo atual e o percentual da meta vindos de GET /cofrinhos/{id}/saldo; cofrinho sem meta mostra "Sem meta"; a limitação correspondente sai do README | ☐ |

## Mapa de cobertura dos critérios de aceite

| Critério | Tarefa | Critério | Tarefa |
|---|---|---|---|
| CA-01 | T-07, T-27 | CA-15 a CA-18 | T-09 |
| CA-02 | T-08 | CA-19 | T-13, T-26 |
| CA-03 | T-07, T-28 | CA-20 | T-24 |
| CA-04 | T-05, T-31 | CA-21 | T-12, T-23 |
| CA-05 | T-11, T-24 | CA-22, CA-23 | T-12 |
| CA-06 | T-14 | CA-24 | T-35 |
| CA-07, CA-08 | T-15 | CA-25 | T-36 |
| CA-09 | T-33, T-46 | CA-26 | T-27 |
| CA-10 | T-23 | CA-27 | T-11 |
| CA-11 | T-20 | CA-28 | T-26 |
| CA-12 | T-39 | CA-13 | T-38 |
| CA-14 | T-31 | CA-29 | T-15, T-31 |
| CA-30 | T-49b | | |
