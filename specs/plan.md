# Plano técnico — Financeiro (Ari & Asafe)

> Descreve **como** implementar o que a `spec.md` (versão 2) pede, respeitando a `constitution.md`.
> Cada decisão tem justificativa e aponta para os requisitos que ela atende.

## 1. Contexto

- Dois usuários, sem login (C-29), uso em ambiente privado.
- Volume pequeno: algumas centenas de lançamentos por ano. Isso permite calcular saldos em memória sem preocupação de desempenho.
- Os dados vêm de uma planilha que serve de gabarito (C-17).
- O sistema é multi-ano (C-28) e tem alertas que dependem da data de hoje (C-30).

## 2. Arquitetura

```
financeiro/
├── src/
│   ├── Financeiro.Domain/           # entidades, regras e calculadoras (sem dependência de nada)
│   ├── Financeiro.Application/      # serviços de aplicação, DTOs, validações
│   ├── Financeiro.Infrastructure/   # EF Core, repositórios, importação .xlsx, relógio
│   └── Financeiro.Api/              # Minimal API, endpoints, ProblemDetails
├── tests/
│   ├── Financeiro.Domain.Tests/         # testes unitários das regras
│   └── Financeiro.Api.Tests/            # testes de integração dos endpoints
├── web/                             # Angular
├── specs/                           # constitution.md, spec.md, plan.md, tasks.md
└── appsettings.Example.json         # modelo da string de conexão, sem senha (a real fica fora do Git)
```

Dependências entre projetos: `Api → Application → Domain` e `Infrastructure → Application`. A `Api` também referencia a `Infrastructure`, **só como raiz de composição**: o `Program.cs` chama o registro de serviços da Infraestrutura (`DbContext`, string de conexão). Os endpoints continuam chamando apenas serviços de aplicação. O Domínio não conhece ninguém (C-06, C-07, C-08).

Fluxo de uma requisição: **Endpoint → Serviço de Aplicação → Repositório (interface do Domínio/Aplicação) → Banco**. O endpoint só converte HTTP em chamada de serviço e devolve o resultado.

## 3. Decisões

| # | Decisão | Justificativa | Atende |
|---|---|---|---|
| D-01 | **Minimal API** com grupos de endpoints por assunto, e não controllers. | É o formato do desafio do Balta, tem menos cerimônia e combina com a regra de que o endpoint não tem lógica. | C-07, C-08 |
| D-02 | **Quatro projetos de código** (Domain, Application, Infrastructure, Api) mais dois de teste. | Separa regra de negócio de banco e de HTTP. As regras do Domínio são testadas sem banco. | C-06, C-13 |
| D-03 | **Serviços de aplicação simples**, sem MediatR, AutoMapper ou FluentValidation. | O projeto é pequeno. Evita dependências sem ganho claro. Mapeamento e validação ficam em código próprio. | C-05 |
| D-04 | **Saldos calculados em memória** por calculadoras puras no Domínio (`SaldoContaCalculator`, `SaldoCofrinhoCalculator`, `ComprometidoCalculator`, `FaturaCalculator`), a partir dos lançamentos carregados do banco. | Saldo nunca é gravado, então nunca fica inconsistente. Com poucas centenas de lançamentos por ano, carregar tudo é barato. Funções puras são fáceis de testar com os exemplos da spec. | C-09, C-13, RN-02 a RN-13 |
| D-05 | **Saldo acumulado desde o início**: saldo inicial (informado uma vez) + todos os movimentos até a data pedida, de qualquer ano. Não há "foto" de saldo por ano. | A virada de ano (RN-18a) passa a ser automática: o saldo final de 2027 é, por definição, o inicial de 2028, e continua correto se alguém editar um lançamento antigo. | RN-18, RN-21, C-28 |
| D-06 | **Pessoa é um enum** (`Ari`, `Asafe`), e cofrinho tem titular `Ari`, `Asafe` ou `Compartilhado`. Sem tabela de usuários. | A spec limita o sistema a duas pessoas e sem login. Um enum é mais simples e mais seguro que uma tabela. Se um dia houver login, migra-se com migration. | seção 3 e 8 da spec |
| D-07 | **Tabelas separadas** por tipo de movimento: `Saida`, `Entrada`, `DepositoCofrinho`, `Transferencia`. | Cada uma tem campos e regras diferentes. Uma tabela única exigiria muitas colunas vazias. | RF-06, RF-09 a RF-11 |
| D-08 | **Séries** (`SerieSaida`) para recorrentes e parceladas. A série gera as linhas de `Saida`, cada uma com `SerieId` e número da parcela. Parcelas são geradas **todas de uma vez**, inclusive em anos seguintes. Recorrentes são geradas até dezembro do ano corrente e, na virada, até dezembro do ano novo. | Dá para editar ou excluir "só esta" ou "esta e as próximas" (B-06) e a virada de ano só precisa estender as recorrentes. | RF-07, RN-18, B-02, B-06 |
| D-09 | **Fatura é calculada, não gravada.** A `Saida` de crédito guarda `FaturaReferencia` (**primeiro dia do mês em que a fatura fecha**, por exemplo 2027-03-01, em DateOnly) e `FaturaVencimento`, calculados **na hora do lançamento** com os dias do cartão daquela data. | Gravar os dois campos na compra garante que mudar o dia do cartão só vale daqui para a frente. Faturas antigas não mudam. | RN-08, B-13 |
| D-10 | **Compatibilidade de cartão sem dias**: se o cartão não tem fechamento e vencimento, `FaturaVencimento` = data da compra. | Reproduz a premissa da planilha e permite que a importação bata com o gabarito. | RN-08, C-17, CA-12 |
| D-11 | **Pagamento de fatura** guardado em `FaturaPagamento` (cartão, mês de referência, data). Serve só para tirar o alerta vermelho. O saldo da conta desconta a fatura **no mês do vencimento**, pago ou não. | É a premissa do PA-12. Evita lançar o mesmo dinheiro duas vezes. Quando as compras de uma mesma fatura têm vencimentos diferentes (o dia do cartão mudou no meio do mês), o alerta usa o vencimento mais cedo. | RF-18, RN-17 |
| D-12 | **Situação da conta fixa** (`Pendente` ou `Paga`, com `DataPagamento`) fica na própria `Saida`. A situação **não muda o saldo** (que segue a regra do mês, como na planilha). Só alimenta alertas. | Mantém o gabarito da planilha e ainda entrega o alerta vermelho. | RF-08, RN-17 |
| D-13 | **Alertas** calculados por um `AlertaService` que lê o relógio injetável `IClock` (fuso America/Sao_Paulo). | Testes controlam a data. Nada é gravado. Só contas fixas (saídas de série) alertam por vencimento; saída avulsa não alerta. | RN-17, C-30 |
| D-14 | **Proteção de saldo negativo** em um serviço de domínio (`SaldoGuard`) chamado pelos serviços de aplicação antes de salvar saída, depósito e transferência. Não se aplica a crédito nem a saídas geradas por série. | Concentra a regra em um lugar testável. | RN-19, CA-21 a CA-23 |
| D-15 | **Painel calculado no back-end**: um endpoint devolve KPIs e as séries dos gráficos já prontas, recebendo os filtros por query string. O Angular só desenha. | Regra de negócio não fica no front-end. | C-08, RF-15 a RF-17 |
| D-16 | **MariaDB** local com EF Core e migrations, usando o pacote `Microting.EntityFrameworkCore.MySql` (fork do Pomelo, MIT, baseado em MySqlConnector) e `MariaDbServerVersion` na configuração. Charset `utf8mb4`. A string de conexão vem de variável de ambiente ou `user-secrets`. Dois bancos: `financeiro` (uso) e `financeiro_test` (testes). | O MariaDB já está instalado na sua máquina, então não precisa de Docker. O pacote oficial do Pomelo no NuGet está na versão 9 (EF Core 9), e o fork da Microting acompanha o EF Core 10 e o .NET 10 do plano. É a **dependência nova** exigida pela C-05. | C-02, C-05, C-22, C-31 |
| D-17 | **Importação** de `.xlsx` com **ClosedXML** (única dependência nova de back-end). Cada linha importada ganha uma chave de origem (mês, categoria, descrição, valor, forma e posição), usada para não duplicar. | ClosedXML é gratuito e permite ler células sem o Excel. A chave de origem atende B-10. | RF-21, B-09, B-10 |
| D-18 | **Angular com componentes standalone** e **ng2-charts (Chart.js)** para os gráficos. Sem biblioteca de UI pesada. | Gráficos de barra, linha e pizza bastam. Chart.js é leve e muito usado. | C-03, C-05 |
| D-19 | **Erros**: validação retorna 400 com `ProblemDetails` (lista de campos com erro), regra de negócio violada (saldo negativo, cofrinho com saldo) retorna **422**, e recurso inexistente retorna 404. | Diferencia dado inválido de regra de negócio e mantém a resposta padronizada. `DomainException` e `RegraDeNegocioException` vêm do Domínio; `ValidationException` e `BusinessRuleException` vêm da Aplicação, para regras que dependem de dados do banco. Cada par devolve o mesmo status. | C-15 |
| D-20 | **Datas**: `DateOnly` para datas de negócio (lançamento, vencimento) e `DateTime` UTC apenas para auditoria. | Lançamento financeiro é um dia, não um instante. Evita erro de fuso. | C-11 |
| D-21 | **Testes de integração em memória** com `WebApplicationFactory`, do pacote `Microsoft.AspNetCore.Mvc.Testing` (versão `10.0.x`), usado **só** no projeto `Financeiro.Api.Tests`. | Pacote oficial da Microsoft para subir a API inteira em memória nos testes, sem abrir porta de rede. Não vai para o código de produção. É **dependência nova** exigida pela C-05. | C-05, C-14 |
| D-22 | **Comprometido** (`ComprometidoCalculator`): a posição é uma data, mas só mês e ano contam; entram lançamentos de meses **estritamente posteriores** (para "início do ano", quem chama passa 31/12 do ano anterior). Compra no crédito, de **qualquer categoria**, conta no mês de `FaturaVencimento` (D-11); sem vencimento, no mês da data da compra (D-10). Dívida fora do crédito conta no mês de `Saida.Data`; dívida paga no crédito conta **uma única vez**, pelo vencimento da fatura. A situação Pendente ou Paga não muda o valor (D-12), e dívida paga com cofrinho também entra. Os ids das categorias de dívida (Financiamento e Renegociações) chegam por parâmetro até a entidade Categoria existir (T-18). Os filtros de responsável e cartão ficam no `PainelCalculator` (T-15). | Fecha os detalhes que a RN-11 não define, seguindo o mesmo critério do saldo da conta: a dívida pesa no mês em que o dinheiro sai. | RN-11, CA-06, C-25 |
| D-23 | **Painel** (`PainelCalculator`): com filtro de pessoa, o Reservado conta só os cofrinhos de que ela é titular; o cofrinho Compartilhado e a dívida sem responsável aparecem só em "Ambos" (RN-01), e dívida paga com o cofrinho Compartilhado conta para a pessoa informada (RN-20). Os filtros de categoria (id), forma de pagamento e cartão (RN-16) só mudam o Comprometido: o de cartão deixa apenas as compras no crédito daquele cartão, o de categoria apenas as saídas daquela categoria e o de forma apenas as saídas naquela forma; Disponível, Reservado e Patrimônio total não mudam, e o Saldo livre usa o Comprometido filtrado. Todos os filtros (pessoa, categoria, forma e cartão) valem juntos, por interseção. Cofrinho inativo continua somando no Reservado. Ano e mês definem a posição, que é responsabilidade de quem chama. Quem chama passa todos os cofrinhos: com filtro de pessoa, saída paga com cofrinho ausente da lista lança exceção. Total de entradas e total de saídas (RF-15) ficam fora do `PainelCalculator`. | Fecha os detalhes que RN-09 a RN-13 e RN-16 não definem, aplicando a RN-01 também a cofrinhos e mantendo cada filtro só nos números a que se aplica. | RN-01, RN-09 a RN-13, RN-16, RN-20, CA-14, CA-29, C-25 |
| D-24 | **Ferramentas de migration**: pacote `Microsoft.EntityFrameworkCore.Design` (versão `10.0.x`, a mesma do EF Core) referenciado **só** na `Api`, que é o projeto de inicialização das migrations, com `PrivateAssets=all`; e a ferramenta `dotnet-ef` (`10.0.x`) instalada como ferramenta local no manifesto `.config/dotnet-tools.json`. As migrations ficam no projeto `Infrastructure`. | O `dotnet ef migrations add` exige o pacote de design no projeto de inicialização. Com `PrivateAssets=all` ele não vira dependência de quem consome a `Api`. O manifesto local fixa a versão da ferramenta para quem clonar o repositório (`dotnet tool restore`). É **dependência nova** exigida pela C-05. | C-05, C-22 |
| D-25 | **Categorias** (T-18): entidade `Categoria` no Domínio, com `Nome` obrigatório (sem espaços nas pontas, até 100 caracteres) e `Ativa`; desativar é idempotente e renomear vale também para categoria desativada. A **carga inicial** das 13 categorias da RF-01 vai numa migration (`HasData`), com ids fixos de 1 a 13 na ordem da RF-01 (Financiamento = 3, Renegociações = 4) e `CriadoEm` fixo em 2026-12-10 00:00 UTC. `Saida.CategoriaId` e `SerieSaida.CategoriaId` ganham chave estrangeira para `Categoria` (sem exclusão em cascata). `GET /categorias` devolve todas, ordenadas por nome, com o campo `ativa`; `?ativas=true` devolve só as ativas, que é a lista usada para novos lançamentos (B-05). `POST` devolve 201 com a categoria criada, `PUT` devolve 200, `POST /desativar` devolve 204, e id inexistente devolve 404. Nome repetido, ao criar ou renomear, é recusado com **422**, inclusive se a outra categoria estiver desativada. O serviço confere antes de gravar, ignorando maiúsculas e espaços nas pontas; a coluna `Nome` tem índice único e collation `utf8mb4_uca1400_ai_ci`, que também não diferencia acentos, então nomes que diferem só por acento ("Veículos" e "Veiculos") colidem. A violação do índice único (por exemplo, duas gravações ao mesmo tempo) também devolve **422**, nunca 500: o repositório a traduz em `UniqueConstraintException` (Aplicação) e o serviço, em `BusinessRuleException`. Os testes de integração preservam as categorias 1 a 13: entre os testes, a fábrica apaga só o que os testes criaram e devolve as 13 aos valores da carga. Os serviços de aplicação são registrados no `Program.cs`, que é a raiz de composição, sem pacote novo na Aplicação. | A RF-01 e a B-05 não definem a carga, a listagem, os códigos de resposta nem o nome repetido. Na migration a carga é versionada (C-22) e os ids das categorias de dívida ficam conhecidos para o Comprometido (D-22). A chave estrangeira protege lançamentos antigos de apontarem para categoria inexistente. | RF-01, B-05, C-15, C-22, C-25 |
| D-26 | **Configuração** (T-19): entidade `Configuracao` no Domínio, com `AnoInicial`, `SaldoInicialContaAri` e `SaldoInicialContaAsafe`, numa **única linha** de id fixo 1 (sem geração automática), para o banco impedir uma segunda linha. `PUT /configuracao` recebe os três campos, todos obrigatórios (faltando algum, 400 com a lista de campos). O primeiro `PUT` cria a configuração; os seguintes só podem **corrigir os saldos iniciais do próprio ano inicial**: um `PUT` com ano diferente do ano inicial gravado é recusado com **422** (RN-21), ou seja, o ano inicial não muda depois de informado. Os dois `PUT` devolvem 200 com a configuração. `GET /configuracao` devolve 200 com os três campos ou **404** se a configuração ainda não foi informada. O ano inicial precisa ser um ano de calendário válido (1 a 9999), sem ano fixo (C-28). O saldo inicial de cada conta aceita zero, mas **não aceita negativo** (400), como o do cofrinho (seção 4) e coerente com a RN-19. A regra da RN-21 fica na entidade (`RegraDeNegocioException`, 422). Se dois primeiros `PUT` chegarem ao mesmo tempo, a chave primária repetida vira `UniqueConstraintException` e o serviço devolve 422 pedindo para tentar de novo, nunca 500; na nova tentativa vale a regra acima. Os saldos iniciais continuam sendo passados ao `SaldoContaCalculator` por quem chama (D-05), o que fica para as tarefas do painel. | O RF-04 e a RN-21 dizem só que o saldo inicial é informado uma vez e vale para o primeiro ano. O critério da T-19 recusa apenas o ano diferente, então a correção de digitação no mesmo ano continua possível. Uma linha de id fixo é a forma mais simples de garantir "uma única linha" (seção 4). | RF-04, RN-21, C-15, C-25, C-28 |
| D-27 | **Cofrinhos** (T-20): a entidade `Cofrinho` ganha `Editar` (nome, titular, objetivo e meta) e `Desativar` (idempotente). `Nome` é obrigatório (sem espaços nas pontas, até 100 caracteres); `Objetivo` é opcional (até 200; vazio vira nulo); `Titular` precisa ser Ari, Asafe ou Compartilhado; saldo inicial e meta aceitam zero e recusam negativo (seção 4), tudo com 400. O **saldo inicial não é editado** pelo `PUT` (o valor real dos cofrinhos iniciais virá da importação, T-37). **Carga inicial** dos 8 cofrinhos da RF-03 numa migration (`HasData`), com ids fixos de 1 a 8 na ordem da RF-03, os nomes da planilha (os 5 por pessoa com o prefixo "Cofrinho ") e titular Compartilhado nos ids 6 (Compartilhado 1) e 8 (Cofrinho Compartilhado 2), saldo inicial 0, meta 0, sem objetivo, ativos e `CriadoEm` fixo em 2026-12-10 00:00 UTC, como no D-25. **Nome repetido** é recusado com **422**, como nas categorias (D-25): o serviço confere antes de gravar, a coluna `Nome` tem índice único com a collation `utf8mb4_uca1400_ai_ci` (sem diferenciar maiúsculas nem acentos), e a violação do índice também vira 422. **Cofrinho desativado** pode ser editado (como renomear categoria desativada). **Trocar o titular** de um cofrinho que já tem depósitos ou saídas é recusado com **422**, porque mudaria a quem pertencem lançamentos antigos (RN-20, D-23); com o mesmo titular, ou sem lançamentos, a edição é aceita. **Excluir** (`DELETE`, 204) é recusado com **422**, oferecendo desativar (B-04, CA-11), se o cofrinho tiver qualquer depósito ou saída ligada a ele, ou, sem lançamentos, saldo inicial diferente de zero. A violação da chave estrangeira do banco (exclusão ao mesmo tempo que um lançamento) vira `ForeignKeyConstraintException` (Aplicação) no repositório e 422 no serviço, nunca 500. `GET /cofrinhos` devolve todos, ordenados por nome, com o campo `ativo`. `POST` devolve 201 (nome, titular, saldo inicial e meta obrigatórios; objetivo opcional), `PUT` devolve 200, `POST /desativar` devolve 204, e id inexistente devolve 404. Enums seguem o JSON padrão da API (número). **Saldo**: `GET /cofrinhos/{id}/saldo?data=AAAA-MM-DD` devolve `cofrinhoId`, `data`, `saldo` e `percentualMeta` (fração, 1 = 100%), calculados pelo `SaldoCofrinhoCalculator` (RN-06, RN-07) com os movimentos até a data, inclusive; `data` é obrigatória (400), sem ano fixo (C-28) e sem ler o relógio (C-30). Os depósitos e as saídas são só **lidos** pelo `ICofrinhoRepository`; o endpoint de depósito é da T-27. Os testes de integração preservam os 8 cofrinhos como as 13 categorias (D-25). | A RF-03 e a B-04 não definem os códigos de resposta, o nome repetido, a edição de cofrinho desativado, a troca de titular nem a rota do saldo. Seguir o padrão das categorias mantém a API uniforme; recusar a troca de titular com lançamentos protege o histórico e o painel por pessoa. | RF-03, RN-06, RN-07, B-04, CA-11, C-15, C-22, C-25 |
| D-28 | **Cartões** (T-21): a entidade `Cartao` ganha `Editar` (nome, pessoa, dia de fechamento e dia de vencimento). `Nome` é obrigatório (sem espaços nas pontas, até 100 caracteres) e `Pessoa` precisa ser Ari ou Asafe: **cartão sem dono é recusado com 400**, porque a RF-05 diz que todo cartão pertence a uma pessoa. Cada dia aceita de 1 a 31 ou nulo; dia 0 ou 32 é recusado com **400**. **Os dois dias vão juntos**: cartão sem nenhum dos dois é aceito (compatibilidade, RN-08 e D-10), e **só um dos dois dias informado é recusado com 400**, porque a RN-08 compara os dois e a compatibilidade vale só para o cartão sem dias. **Nome repetido** para a mesma pessoa é recusado com **422**; a Ari e o Asafe podem ter cartões com o mesmo nome (por exemplo, dois "Nubank"). O serviço confere antes de gravar, há índice único em (`Pessoa`, `Nome`) com a collation `utf8mb4_uca1400_ai_ci` (sem diferenciar maiúsculas nem acentos, como no D-25), e a violação do índice também vira 422. **Alterar os dias** de um cartão que já tem compras é aceito e **não recalcula nada**: cada compra no crédito guarda `FaturaReferencia` e `FaturaVencimento` calculados no lançamento (D-09), então os dias novos valem só para as compras lançadas depois (B-13); faturas já gravadas não mudam, e vencimentos diferentes na mesma fatura seguem o D-11. **Trocar a pessoa** de um cartão que já tem compras (`Saida`) ou séries (`SerieSaida`) é recusado com **422**, porque mudaria de quem é a conta que paga faturas antigas (RN-08); sem lançamentos, a troca é aceita. O `PUT` não muda `Ativo` (desativar cartão não faz parte da T-21). `GET /cartoes` devolve todos, ordenados por nome (e por id no empate), com o campo `ativo`. `POST` devolve 201 (nome e pessoa obrigatórios; dias opcionais), `PUT` devolve 200, e id inexistente devolve 404. Enums seguem o JSON padrão da API (número). | A RF-05 e a H-15 não definem só um dos dias informado, nome repetido, troca de dono nem os códigos de resposta. Exigir os dois dias juntos evita um cartão meio configurado que a RN-08 não sabe tratar. O nome único por pessoa segue as categorias e os cofrinhos sem impedir que cada um tenha o mesmo banco. Recusar a troca de dono com lançamentos protege o saldo de cada conta. | RF-05, H-15, RN-08, B-11, B-13, D-09, D-10, D-11, C-15, C-22, C-25 |

## 4. Modelo de dados

Valores monetários são `decimal(18,2)`. Todas as tabelas têm `Id` (int) e `CriadoEm`.

**Cadastros**
- `Categoria`: Nome, Ativa.
- `Cofrinho`: Nome, Titular (Ari/Asafe/Compartilhado), Objetivo, SaldoInicial, Meta, Ativo. SaldoInicial e Meta aceitam zero, mas nunca negativo.
- `Cartao`: Nome, Pessoa, DiaFechamento (nulo), DiaVencimento (nulo), Ativo.
- `Configuracao`: AnoInicial, SaldoInicialContaAri, SaldoInicialContaAsafe (uma única linha).

**Movimentos**
- `SerieSaida`: Tipo (Recorrente/Parcelada), Descricao, CategoriaId, Valor, Forma, Pessoa (nula), CartaoId (nulo), DiaVencimento, DataInicio, DataFim (nula), TotalParcelas (nula), Ativa.
- `Saida`: Data, CategoriaId, Descricao, Valor, FormaPagamento, Pessoa (nula), CartaoId (nulo), CofrinhoId (nulo), PessoaCofrinhoCompartilhado (nula), Vencimento (nulo), Situacao (Pendente/Paga), DataPagamento (nula), FaturaReferencia (nula), FaturaVencimento (nula), SerieId (nulo), NumeroParcela (nulo), OrigemImportacao (nula).
- `Entrada`: Data, Tipo, Valor, Pessoa, Descricao, OrigemImportacao (nula).
- `DepositoCofrinho`: Data, Valor, CofrinhoId, ContaOrigem (Ari/Asafe).
- `Transferencia`: Data, Valor, Descricao, Sentido (AriParaAsafe/AsafeParaAri).
- `FaturaPagamento`: CartaoId, MesReferencia (primeiro dia do mês, igual à FaturaReferencia), DataPagamento.

**Enums:** `FormaPagamento` (Pix, Debito, Credito, Vr, Vt, Dinheiro, BoletoDebitoAuto, Cofrinho, ADefinir), `TipoEntrada`, `Pessoa`, `TitularCofrinho`, `SituacaoConta`.

**Índices e restrições:** índice em `Saida(Data)`, `Saida(SerieId)`, `Entrada(Data)`; índice único em `OrigemImportacao` (onde não nulo); `Valor > 0` por restrição de banco em todos os movimentos.

## 5. Contratos da API

Prefixo `/api`. Todos os filtros opcionais vão em query string. O ano e o mês são sempre parâmetros (C-28).

**Cadastros**
- `GET /categorias?ativas`, `POST /categorias`, `PUT /categorias/{id}`, `POST /categorias/{id}/desativar`
- `GET/POST /cofrinhos`, `PUT /cofrinhos/{id}`, `POST /cofrinhos/{id}/desativar`, `DELETE /cofrinhos/{id}` (422 se tiver saldo ou lançamentos)
- `GET /cofrinhos/{id}/saldo?data` · devolve `saldo` e `percentualMeta` (ver D-27)
- `GET/POST /cartoes`, `PUT /cartoes/{id}` (dia de fechamento e vencimento de 1 a 31); ver D-28
- `GET/PUT /configuracao` (ano inicial e saldos iniciais das contas; ver D-26)

**Movimentos**
- `POST /saidas` · corpo: `data, categoriaId, descricao, valor, forma, pessoa?, cartaoId?, cofrinhoId?, pessoaCofrinho?, vencimento?, recorrencia?{tipo, fim?}, parcelas?`
- `GET /saidas?ano&mes&pessoa&categoriaId&forma&cartaoId` · `PUT /saidas/{id}?escopo=somente-esta|esta-e-proximas` · `DELETE /saidas/{id}?escopo=...`
- `POST /saidas/{id}/pagar` · corpo: `{ dataPagamento }` (422 se a forma for "A definir")
- `POST /entradas`, `GET /entradas?ano&mes&pessoa`, `PUT`, `DELETE`
- `POST /cofrinhos/{id}/depositos` · corpo: `{ data, valor, contaOrigem }` (obrigatório em compartilhado)
- `POST /transferencias`, `GET /transferencias?ano&mes`, `DELETE`

**Cartões e faturas**
- `GET /cartoes/{id}/faturas?ano` · devolve, por mês: total, data de fechamento, vencimento e situação
- `POST /cartoes/{id}/faturas/{mesReferencia}/pagar` · corpo: `{ dataPagamento }`

**Painel e alertas**
- `GET /painel?ano&mes&pessoa&categoriaId&forma&cartaoId&posicao` · devolve: `disponivel, reservado, comprometido, patrimonio, saldoLivre, entradas, saidas` e as séries dos 7 gráficos
- `GET /painel/detalhamento?ano&mes&pessoa&categoriaId&forma&cartaoId` · itens agrupados por descrição (RN-15)
- `GET /alertas` · lista de `vencida`, `vence-em-breve` e `saldo-negativo`

**Virada de ano e importação**
- `POST /anos/{ano}/virar` · cria o ano a partir do anterior (RN-18). Repetir a chamada não duplica nada (B-14)
- `POST /importacao` · envia o `.xlsx`; devolve relatório com linhas importadas, ignoradas e motivo

**Erros:** 400 com `ProblemDetails` e lista de campos, 404 e 422 com `title` e `detail` em português.

## 6. Estratégia de testes

- **Unitários (Domain.Tests):** um conjunto por calculadora, com os exemplos numéricos dos critérios CA-01 a CA-29. O nome do teste começa com o identificador (`CA15_CompraNoDiaDoFechamento_EntraNaFaturaDoMes`).
- **Integração (Api.Tests):** um teste de caminho feliz por endpoint, rodando contra o banco **`financeiro_test` do MariaDB**, recriado a cada execução (o banco em memória do EF Core se comporta diferente do MariaDB e esconderia erros). Um teste por regra que retorna 422.
- **Gabarito:** um teste que importa uma planilha de exemplo (fictícia, C-23) e compara os totais com valores esperados calculados na planilha (CA-12).
- **Relógio fixo:** todos os testes de alerta usam um `FakeClock`.

## 7. Riscos

| # | Risco | Como lidar |
|---|---|---|
| R-01 | Regras de fechamento de fatura variam por banco (dia do fechamento, compras no dia). | Regra isolada em `FaturaCalculator`, com testes. Conferir com os cartões reais (PA-10). |
| R-02 | Sem login, qualquer pessoa com acesso à rede vê tudo. | C-29: só ambiente privado. Autenticação fica para a próxima versão. |
| R-03 | O bloqueio de saldo negativo pode atrapalhar o planejamento antecipado. | Exceções de crédito e séries (RN-19) e confirmação do PA-09. |
| R-04 | A importação depende do layout da planilha. | Ler pelos nomes das abas e dos cabeçalhos, e devolver relatório claro de linhas ignoradas. |
| R-05 | Recorrentes sem data final só existem até o fim do ano gerado, então o Comprometido não vê o futuro além disso. | Comportamento documentado na RN-11. A virada de ano estende a série. |
| R-06 | Gabarito só vale com cartões sem dias cadastrados (compatibilidade). | Declarado em C-17 e CA-12. |
| R-07 | Calcular tudo em memória pode ficar lento depois de muitos anos. | Medir ao final de cada tarefa de saldo. Se passar de 500 ms, cachear saldos de anos fechados. |
| R-08 | O provedor `Microting.EntityFrameworkCore.MySql` é um fork mantido pela comunidade, não o pacote oficial do Pomelo. | Fixar a versão `10.0.x` no `.csproj`. Isolar o acesso ao banco na Infraestrutura (D-02), para poder trocar de provedor sem mexer no Domínio. |
| R-09 | Os testes de integração precisam do MariaDB rodando. | Documentar no README como criar os bancos `financeiro` e `financeiro_test`. |
