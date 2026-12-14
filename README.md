# Financeiro (Ari & Asafe)

Sistema financeiro de um casal, criado a partir da planilha que fazia esse controle e conduzido com Spec Driven Development (SDD): primeiro a especificação, depois o código. Ele registra entradas, saídas, depósitos em cofrinhos e transferências, e calcula o saldo de cada pessoa e de cada cofrinho. Também cuida de cartões e faturas, avisa sobre contas vencidas, mostra um painel com gráficos e importa a planilha de origem.

> **ATENÇÃO: este sistema NÃO tem login.**
> Quem alcança o endereço dele vê, altera e apaga tudo. Use só na própria máquina ou em uma rede privada de confiança. **Não exponha à internet**: nada de redirecionar portas no roteador, túnel público ou hospedagem aberta.

## Pré-requisitos

| Ferramenta | Versão usada | Observação |
|---|---|---|
| SDK do .NET | 10.0 | |
| Node.js | 22.22.3 | O Angular CLI do projeto aceita `^22.22.3`, `^24.15.0` ou `>=26.0.0` |
| npm | 10.9.8 | Indicada em `web/package.json` |
| MariaDB | 11.8 | Precisa estar rodando, inclusive para os testes |

O `dotnet-ef` (10.0.14) é uma ferramenta local do repositório, declarada em `.config/dotnet-tools.json`. Não é preciso instalar nada global: o passo 3 a restaura.

Os comandos abaixo são para o bash, no Linux. Salvo indicação, rode-os na raiz do repositório.

## Como rodar

### 1. Criar os bancos e o usuário

Abra o MariaDB como administrador:

```bash
sudo mariadb
```

Execute, trocando `troque-esta-senha` por uma senha sua:

```sql
CREATE DATABASE financeiro CHARACTER SET utf8mb4;
CREATE DATABASE financeiro_test CHARACTER SET utf8mb4;
CREATE USER 'financeiro'@'localhost' IDENTIFIED BY 'troque-esta-senha';
GRANT ALL PRIVILEGES ON financeiro.* TO 'financeiro'@'localhost';
GRANT ALL PRIVILEGES ON financeiro_test.* TO 'financeiro'@'localhost';
exit
```

- `financeiro` é o banco de uso.
- `financeiro_test` é só dos testes, que **apagam tudo o que há nele** a cada execução. Nunca guarde dados ali.

### 2. Configurar as strings de conexão

A senha não vai para o repositório. Guarde as strings no `user-secrets` do .NET, que grava fora da pasta do projeto:

```bash
dotnet user-secrets set "ConnectionStrings:Financeiro" "Server=localhost;Port=3306;Database=financeiro;User=financeiro;Password=troque-esta-senha;CharSet=utf8mb4" --project src/Financeiro.Api
dotnet user-secrets set "ConnectionStrings:FinanceiroTest" "Server=localhost;Port=3306;Database=financeiro_test;User=financeiro;Password=troque-esta-senha;CharSet=utf8mb4" --project src/Financeiro.Api
```

O modelo, sem senha, está em `src/Financeiro.Api/appsettings.Example.json`. Não escreva a senha em nenhum `appsettings`.

Se preferir variáveis de ambiente, use os nomes com dois sublinhados. Elas valem só para o terminal em que foram definidas e têm prioridade sobre o `user-secrets`:

```bash
export ConnectionStrings__Financeiro="Server=localhost;Port=3306;Database=financeiro;User=financeiro;Password=troque-esta-senha;CharSet=utf8mb4"
export ConnectionStrings__FinanceiroTest="Server=localhost;Port=3306;Database=financeiro_test;User=financeiro;Password=troque-esta-senha;CharSet=utf8mb4"
```

### 3. Criar as tabelas

```bash
dotnet tool restore
dotnet restore
dotnet ef database update --project src/Financeiro.Infrastructure --startup-project src/Financeiro.Api
```

O comando aplica as migrations no banco `financeiro` e já grava as 13 categorias e os 8 cofrinhos iniciais. O `financeiro_test` não precisa deste passo: os testes montam as tabelas sozinhos. Repita o comando sempre que uma versão nova trouxer migrations.

### 4. Subir a API

```bash
dotnet run --project src/Financeiro.Api --launch-profile http
```

A API fica em `http://localhost:5127`. Para conferir, em outro terminal:

```bash
curl http://localhost:5127/api/saude
```

A resposta é `{"status":"ok"}`. Ela mostra que a API está no ar, mas não testa o banco; para isso, use `curl http://localhost:5127/api/categorias`, que deve listar as categorias.

### 5. Subir o front-end

Com a API rodando, em outro terminal:

```bash
cd web
npm install
npm start
```

Abra `http://localhost:4200` no navegador. O servidor do Angular repassa tudo o que começa com `/api` para `http://localhost:5127`, conforme `web/proxy.conf.json`. Se mudar a porta da API, mude também nesse arquivo.

### 6. Primeiro uso

Há dois caminhos:

- **Começar do zero**: em Cadastros, na aba Saldo inicial, informe o ano inicial e o saldo das duas contas. O ano inicial não pode ser trocado depois; os saldos podem ser corrigidos.
- **Começar pela planilha**: veja [Importar a planilha](#importar-a-planilha). Ela já traz os saldos iniciais.

### Acessar pelo celular, na mesma rede

Pare o `npm start` e suba o front aceitando conexões da rede:

```bash
cd web
npm start -- --host 0.0.0.0
```

Descubra o IP do computador com `hostname -I` e abra no celular `http://IP-DO-COMPUTADOR:4200`. A API continua só em `localhost`, porque quem fala com ela é o servidor do Angular.

Cuidados:

- Enquanto estiver assim, **qualquer aparelho da rede tem acesso completo, sem senha**. Faça isso só em uma rede privada de confiança, nunca em Wi-Fi público ou de visitantes, e volte ao `npm start` comum quando terminar.
- Se o celular não conectar, o firewall pode estar bloqueando a porta 4200. Libere-a só para a sua rede. Com o `ufw`, ajustando a faixa para a sua:

```bash
sudo ufw allow from 192.168.0.0/24 to any port 4200 proto tcp
```

Para desfazer, use `sudo ufw delete allow from 192.168.0.0/24 to any port 4200 proto tcp`.

## Importar a planilha

A importação **não tem "desfazer"**. Faça antes um backup do banco, em uma pasta fora do repositório, porque ele contém os seus dados:

```bash
mariadb-dump -u financeiro -p --single-transaction financeiro > ~/financeiro-backup.sql
```

Em instalações mais antigas, o comando se chama `mysqldump`. Para voltar ao backup, com a API parada:

```bash
mariadb -u financeiro -p financeiro < ~/financeiro-backup.sql
```

**Pela tela**: abra "Importar planilha", informe o ano, escolha o arquivo e clique em Importar.

**Pelo curl**:

```bash
curl -F "arquivo=@/caminho/da/planilha.xlsx" "http://localhost:5127/api/importacao?ano=2027"
```

O arquivo precisa ser `.xlsx`, ter até 5 MB e seguir o layout da planilha de origem, com as abas DASHBOARD, COFRINHOS, ENTRADAS e SAÍDAS. As células são lidas por posição fixa, descrita no D-50 do `specs/plan.md`. O ano vai até o ano atual mais um.

No fim aparece um relatório com o que foi importado e o que foi ignorado, com o motivo. Ele não fica guardado: confira antes de sair da tela.

**Importar de novo** é permitido e não duplica lançamentos. Cada um guarda uma chave de origem, formada por ano, mês, aba, categoria (ou pessoa), descrição e posição entre as linhas iguais. Na reimportação, cada linha de lançamento cai em um destes casos:

- **Nova**: é gravada.
- **Já importada**: nada acontece.
- **Divergente**: o valor, a forma ou a conta da planilha é diferente do que está gravado. O sistema **não sobrescreve**; mostra os dois lados para você corrigir pelo app, se for o caso.
- **Ignorada**: não pôde ser importada, e o relatório diz por quê.

Os saldos iniciais são a exceção: se mudarem na planilha, vale o valor dela, e o relatório avisa.

## Rodar os testes

Os testes da API usam o banco `financeiro_test`, então o MariaDB precisa estar rodando e a string `FinanceiroTest`, configurada. Eles se recusam a rodar em um banco com outro nome.

Back-end:

```bash
dotnet test
```

Front-end, depois do `npm install`:

```bash
cd web
npx ng test --watch=false
```

Critérios de aceite, na raiz:

```bash
scripts/verificar-criterios.sh
```

O script lê os 30 critérios da `specs/spec.md` (CA-01 a CA-30), roda todas as suítes e confere se cada critério tem ao menos um teste passando com o identificador no nome. Ele termina com erro se algum critério ficar descoberto ou se qualquer teste falhar.

## Estrutura do repositório

```
src/
  Financeiro.Domain/          regras de negócio e cálculos, sem banco nem HTTP
  Financeiro.Application/     casos de uso
  Financeiro.Infrastructure/  banco de dados, migrations e leitura da planilha
  Financeiro.Api/             endpoints
tests/
  Financeiro.Domain.Tests/    testes unitários das regras
  Financeiro.Api.Tests/       testes de integração, com o MariaDB
web/                          front-end em Angular
scripts/                      conferência dos critérios de aceite
specs/                        documentos que guiaram o projeto
```

O projeto foi conduzido pelos quatro documentos de `specs/`, nesta ordem:

1. `constitution.md`: as regras que valem para tudo, como arquitetura, qualidade e segurança.
2. `spec.md`: o que o sistema faz e por quê, com os critérios de aceite.
3. `plan.md`: como fazer, com as decisões numeradas (D-01 em diante) e os contratos da API.
4. `tasks.md`: as tarefas, feitas uma por vez, cada uma ligada a um requisito.

Quando o código pedia algo que os documentos não previam, o documento era atualizado primeiro. Cada critério de aceite virou ao menos um teste com o mesmo identificador.

## O que foi implementado

- **Fundação**: projetos separados em camadas, relógio controlável nos testes e erros padronizados em português.
- **Domínio**: cálculo de saldos, faturas, séries de lançamentos, alertas e indicadores do painel, e o bloqueio de lançamentos que deixariam o saldo negativo. Compras no crédito e contas em série não são bloqueadas, só alertadas.
- **Persistência**: MariaDB com migrations. Saldos nunca são gravados; são sempre calculados a partir dos lançamentos.
- **Cadastros**: categorias, cofrinhos, cartões e saldo inicial. Categorias e cofrinhos podem ser desativados e depois reativados, sem mudar nenhum saldo. A lista de cofrinhos mostra o saldo atual e o percentual da meta de cada um.
- **Movimentos**: entradas, saídas únicas, recorrentes e parceladas, depósitos, transferências e faturas, com edição e exclusão dos lançamentos e marcação de contas e faturas como pagas.
- **Painel e alertas**: sete indicadores, sete gráficos e o detalhamento por item, com filtros, e avisos de conta vencida, conta que vence em até 3 dias e saldo negativo.
- **Virada de ano**: estende as contas recorrentes ao ano novo, sem duplicar se for repetida.
- **Importação**: lê a planilha, mostra um relatório e pode ser repetida sem duplicar.
- **Front-end**: telas para tudo isso em Angular, adaptadas ao celular.
- **Fechamento**: conferência automática dos critérios de aceite, reforço na validação dos dados recebidos, reativação de cadastros e este README.

## Limitações conhecidas e decisões

**Acesso e execução**

- Não há login nem perfis: todos veem e alteram tudo.
- O sistema é feito para duas pessoas, Ari e Asafe, fixas no código.
- O front-end roda pelo servidor de desenvolvimento do Angular; não há pacote pronto para instalar em um servidor.

**Cadastros**

- Cartão não tem desativar nem reativar, e também não pode ser excluído.
- Categoria não pode ser excluída, só desativada.
- O nome de um item desativado continua ocupado para um cadastro novo. Para voltar a usá-lo, reative o item.
- O saldo inicial de um cofrinho só é informado ao criá-lo ou pela importação.

**Lançamentos e contas**

- O dia de vencimento de uma série não é editável: exclua "esta e as próximas" e crie de novo.
- Não há "desfazer pagamento". Dá para corrigir a data pagando de novo, mas só pela API: a tela não mostra o botão em conta ou fatura já paga.
- Marcar como paga não muda o saldo, só tira o alerta. A conta desconta no mês do lançamento, e a fatura, no mês do vencimento.
- Entradas, saídas, depósitos e transferências com data anterior ao ano inicial são aceitos e entram no saldo.

**Cartões e painel**

- A data de fechamento mostrada na fatura usa o dia de fechamento atual do cartão. Se ele mudar, as faturas antigas passam a mostrar outra data; o vencimento e as compras delas não mudam (D-41).
- O Total de saídas é por competência: a compra no crédito conta no mês da compra.
- O gráfico de faturas é por mês de vencimento; a lista de faturas é por mês de fechamento.
- Contas recorrentes só existem até dezembro do último ano gerado, então o Comprometido não enxerga além disso até a próxima virada.

**Virada de ano**

- Só aceita até o ano atual mais um, e não tem "desfazer".
- Se todos os meses de um ano forem apagados um a um com "só esta", eles voltam em uma nova virada. Para encerrar a conta, use "esta e as próximas" (D-47).

**Importação**

- Lançamento importado e depois excluído pelo app volta a ser criado se a planilha for importada de novo (D-53).
- Mudar a categoria, a descrição ou o mês de uma linha na planilha cria um lançamento novo, e o antigo continua.
- Apagar uma linha na planilha não apaga o lançamento no sistema.
- Cofrinho ou cartão renomeado no app é recriado na reimportação, e o cofrinho recriado recebe de novo o saldo inicial da planilha.
- Resgate de cofrinho não é importado. Aporte em cofrinho Compartilhado e saída paga com ele também não, porque a planilha não diz quem fez.
- A planilha não tem transferências; lance-as pelo app.
- Todo lançamento importado fica no dia 1 do mês, porque a planilha só informa o mês.
- Valores repetidos em vários meses entram como lançamentos avulsos, sem série, e por isso não são estendidos na virada de ano.
- Os blocos de CARTÃO da planilha vão para a categoria Extras. PREVIDÊNCIA vira Previdência & Seguros, ABASTECIMENTOS vira Veículos e MERCADO vira Alimentação.
- Linha ligada a uma categoria, cartão ou cofrinho desativado é ignorada. Depois de reativar, importe de novo.


## Neste processo eu aprendi

- **Como funciona o Spec Driven Development (SDD).** Aprendi a elaborar e a usar os quatro documentos que guiam o projeto: a *constitution* (as regras que valem para tudo), a *spec* (o que o sistema deve fazer e como saber se está certo), o *plan* (as decisões técnicas e o desenho da solução) e as *tasks* (o trabalho dividido em tarefas pequenas, em ordem). Cada documento tem uma função, e juntos deixam o projeto claro antes de escrever qualquer código.
- **Registrar primeiro na documentação, depois no código.** Toda mudança de regra ou de decisão é anotada antes na documentação e só depois vai para o código. Assim o código segue o que foi decidido, e a documentação não fica desatualizada.
- **Revisar e tomar as decisões pertinentes ao projeto.** Em cada etapa, li o que foi entregue, conferi com a spec e decidi o que aprovar, o que corrigir e o que deixar para depois. Aprendi que a decisão final é de quem conduz o projeto, e que cada decisão importante precisa ficar registrada.
- **Testes ligados aos critérios de aceite.** Cada critério da spec tem um teste com o identificador no nome, e um script confere se todos existem e passam.
- **Regra no lugar certo.** As regras de negócio ficam na API, e a tela só mostra o que ela devolve.
- **Revisar o trabalho da IA.** Aprendi a conferir cada entrega contra a spec, a refazer as contas à mão e a pedir correção quando algo não bate.
- **Usar o MariaDB em um projeto.** Aprendi a criar os bancos e o usuário, configurar a conexão sem colocar a senha no repositório e aplicar as migrations.
- **O fluxo entre front, back e banco.** Consolidei o entendimento de como uma informação percorre o sistema: da tela em Angular para a API em .NET e para o banco, e o caminho de volta.
- **Como projetar um sistema fullstack.** Aprendi a pensar o sistema inteiro, dividindo em camadas e em tarefas, antes de começar a construir.
