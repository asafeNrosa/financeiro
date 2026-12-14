# Especificação — Financeiro (Ari & Asafe), a partir de 2027

> Descreve **o quê** e **por quê**. Não define tecnologia (isso fica no `plan.md`).
> Origem: a planilha `Financeiro_2027_BI_v4.xlsx`, usada como protótipo e como gabarito.
> Versão 2: incorpora as respostas do passo de clarificação (seção 10).

## 1. Problema

O casal controla as finanças em uma planilha. Ela funciona, mas tem limites:
- só abre bem em computador, e um por vez;
- exige conhecer as fórmulas para não quebrar nada (apagar uma linha gera erros);
- lançamentos parcelados e recorrentes são digitados mês a mês, célula a célula;
- não avisa contas vencidas nem fatura de cartão a pagar;
- cada ano exige uma planilha nova, copiada à mão;
- é fácil confundir **patrimônio** com **dinheiro livre para gastar**.

## 2. Objetivo

Um sistema em que Ari e Asafe lançam entradas, saídas, depósitos em cofrinhos e transferências, acompanham vencimentos e veem um painel que separa claramente:

| Conceito | Significado |
|---|---|
| **Disponível** | Dinheiro que existe nas contas |
| **Reservado** | Dinheiro guardado nos cofrinhos |
| **Comprometido** | Dívidas, faturas e parcelas ainda por pagar |

O sistema funciona **a partir de 2027 e nos anos seguintes**, sem recomeçar do zero a cada ano.

Sucesso significa: com os mesmos dados da planilha, o sistema mostra os mesmos saldos, e os dois conseguem lançar um gasto em menos de 30 segundos.

## 3. Usuários

- **Ari** e **Asafe**, cada um com suas contas, cartões e cofrinhos.
- **Primeira versão sem login**: a pessoa escolhe quem ela é (ou o responsável) em cada lançamento. Ambos enxergam **tudo** do casal.

## 4. Histórias de usuário

- H-01. Como usuário, quero **cadastrar categorias e formas de pagamento** para classificar meus lançamentos.
- H-02. Como usuário, quero **lançar uma saída** (data, categoria, descrição, valor, forma de pagamento) para saber onde o dinheiro vai.
- H-03. Como usuário, quero lançar uma saída **recorrente** ou **parcelada** uma única vez, sem digitar mês a mês.
- H-04. Como usuário, quero **lançar uma entrada** (salário, comissão, vale, VR, VT, 13º, outros) na conta de um de nós.
- H-05. Como usuário, quero **criar cofrinhos** com saldo inicial, titular e meta, e acompanhar o percentual da meta.
- H-06. Como usuário, quero **guardar dinheiro em um cofrinho** indicando de qual conta ele sai.
- H-07. Como usuário, quero **pagar uma saída com um cofrinho**.
- H-08. Como usuário, quero registrar **transferências** entre Ari e Asafe, nos dois sentidos.
- H-09. Como usuário, quero informar o **saldo inicial** das contas na primeira vez que uso o sistema.
- H-10. Como usuário, quero um **painel** com disponível, reservado, comprometido, patrimônio, saldo livre, entradas e saídas.
- H-11. Como usuário, quero **filtrar o painel** por ano, mês, responsável, categoria, forma de pagamento e cartão.
- H-12. Como usuário, quero ver **gráficos**: entradas × saídas, evolução do saldo, despesas por categoria, gastos por responsável, evolução dos cofrinhos, faturas dos cartões e transferências.
- H-13. Como usuário, quero ver o **detalhamento de uma categoria por item** (em Veículos: mecânica, bateria, abastecimento).
- H-14. Como usuário, quero **importar os dados da planilha** para não digitar tudo de novo.
- H-15. Como usuário, quero **cadastrar meu cartão de crédito** com o dia de fechamento e o dia de vencimento da fatura, para o sistema saber em que fatura cada compra cai.
- H-16. Como usuário, quero que **contas fixas tenham data de vencimento**, que eu possa marcá-las como pagas e que as vencidas e não pagas apareçam com **alerta vermelho**.
- H-17. Como usuário, quero **virar o ano** e ter as contas que continuam adicionadas ao ano novo, na mesma estrutura.
- H-18. Como usuário, quero ser **alertado de saldo negativo** e impedido de lançar saídas que o deixem negativo.
- H-19. Como usuário, quero usar um **cofrinho compartilhado** informando de qual conta a movimentação é feita.

## 5. Requisitos funcionais

**Cadastros**
- RF-01. O sistema tem as categorias: Casa, Veículos, Financiamento, Renegociações, Previdência & Seguros, Assinaturas, Igreja, Missões, Lazer, Presentes, Extras, Saúde e Alimentação. (Abastecimentos faz parte de Veículos.) O usuário pode criar, renomear, desativar e **reativar** categorias (B-05).
- RF-02. O sistema tem as formas de pagamento: PIX, Débito, Crédito, VR, VT, Dinheiro, Boleto / Débito automático e "A definir". PIX, Débito, Crédito, VR e VT existem **por pessoa** (por exemplo, "Crédito Ari").
- RF-03. Cada **cofrinho** tem nome, titular (Ari, Asafe ou Compartilhado), objetivo, saldo inicial e meta. Cofrinhos iniciais (8), com os nomes da planilha: Cofrinho Ari - Dia a dia, Cofrinho Ari - Cartão e Cofrinho Ari - Guardado (titular Ari); Cofrinho Asafe - Carro e Cofrinho Asafe - Escondido (titular Asafe), com o titular dado pelo nome; e os 3 livres: Compartilhado 1 (titular Compartilhado), Cofrinho Nubank (titular Asafe) e Cofrinho Compartilhado 2 (titular Compartilhado). Todos os cofrinhos, inclusive os iniciais, podem ser renomeados. Um cofrinho desativado pode ser **reativado** (B-04).
- RF-04. Cada pessoa tem **saldo inicial** da conta, informado uma única vez, na data de início de uso (01/01/2027).
- RF-05. Cada **cartão de crédito** pertence a uma pessoa e tem nome, **dia de fechamento** e **dia de vencimento** da fatura. O usuário pode cadastrar e editar o seu cartão. Um cartão sem os dois dias preenchidos usa a regra de compatibilidade da RN-08.

**Lançamentos**
- RF-06. Uma **saída** tem: data, categoria, descrição, valor e forma de pagamento (que pode ser "A definir"). Se a forma for Crédito, informa-se também o cartão.
- RF-07. Uma saída pode ser **única**, **recorrente** (valor fixo, todo mês, sem data final ou com data final) ou **parcelada** (N parcelas). O sistema gera os lançamentos de cada mês, **inclusive em anos seguintes**, no caso de parcelas.
- RF-08. Uma **conta fixa** (saída recorrente ou parcelada) exige **data de vencimento** (dia do mês) e tem situação **Pendente** ou **Paga**. O usuário marca como paga informando a data do pagamento.
- RF-09. Uma **entrada** tem: data, tipo (Salário fixo, Comissão, Vale, VR, VT, 1ª parcela do 13º, 2ª parcela do 13º, Outros), valor, pessoa e conta de destino. Entradas são **sempre lançadas à mão**, sem recorrência.
- RF-10. Um **depósito em cofrinho** tem: data, valor, cofrinho de destino e conta de origem.
- RF-11. Uma **transferência** tem: data, valor, descrição e sentido (Ari → Asafe ou Asafe → Ari).
- RF-12. Qualquer lançamento pode ser **editado e excluído**.
- RF-13. Toda movimentação de um cofrinho **Compartilhado** (depósito ou saída paga com ele) exige informar **qual pessoa/conta** está fazendo a transação.

**Cálculos, alertas e painel**
- RF-14. O sistema calcula, por mês e por ano, o saldo de cada conta, o saldo de cada cofrinho e o total do casal.
- RF-15. O painel mostra: Disponível, Reservado, Comprometido, Patrimônio total, Saldo livre, Total de entradas e Total de saídas.
- RF-16. O painel aceita os filtros de ano, mês, responsável (Ari, Asafe ou Ambos), categoria, forma de pagamento e cartão, e uma **posição dos saldos** (início do ano ou fim de um mês).
- RF-17. O painel exibe os gráficos da história H-12 e o detalhamento por item da história H-13.
- RF-18. O sistema mostra **faturas de cartão** por mês, com total, data de fechamento e data de vencimento.
- RF-19. O sistema exibe **alerta vermelho** para conta fixa ou fatura **vencida e não paga**, e **alerta de saldo negativo**.
- RF-20. A operação **Virar o ano** cria o ano novo a partir do anterior: leva os saldos finais como saldos iniciais e adiciona as contas que continuam (RN-18).
- RF-21. A **importação** lê a planilha e cria cofrinhos, saldos iniciais e lançamentos, e mostra um relatório com o que foi importado e o que foi ignorado.

## 6. Regras de negócio

- RN-01. **Responsável** de um lançamento = a pessoa da forma de pagamento ("PIX Asafe" → Asafe). Formas sem pessoa ("A definir", Boleto, Dinheiro) ficam **sem responsável**: aparecem apenas em "Ambos".
- RN-02. **Saldo da conta de uma pessoa** = saldo inicial + entradas na conta − saídas pagas por PIX, Débito, VR ou VT dela − faturas de cartão dela com vencimento no período − depósitos em cofrinhos que saem dela + transferências recebidas − transferências enviadas.
- RN-03. **Depósito em cofrinho** aumenta o cofrinho e diminui a conta de origem no mesmo valor. O total do casal (contas + cofrinhos) não muda.
- RN-04. **Saída paga com cofrinho** diminui o saldo do cofrinho e **não** altera nenhuma conta.
- RN-05. **Transferência** diminui a conta de quem envia e aumenta a de quem recebe, no mesmo valor. O total do casal não muda.
- RN-06. **Saldo de um cofrinho** = saldo inicial + depósitos − saídas pagas com ele.
- RN-07. **Percentual da meta** = saldo do cofrinho ÷ meta. Se a meta for 0, o percentual é 0.
- RN-08. **Fatura do cartão.** Compra no crédito feita **até o dia de fechamento** (inclusive) entra na fatura que fecha **neste mês**; compra **depois** do fechamento entra na fatura **do mês seguinte**. A fatura vence no **dia de vencimento**: se esse dia for **maior** que o dia de fechamento, vence no mesmo mês do fechamento; se for **menor ou igual**, vence no mês seguinte. A comparação usa os dias **cadastrados** no cartão, antes do ajuste de fim de mês da B-11. O valor da fatura sai da conta da dona do cartão **no mês do vencimento**. **Compatibilidade:** cartão sem dias cadastrados considera a compra paga pela dona **no próprio mês do lançamento** (premissa da planilha).
- RN-09. **Disponível** = soma das contas na posição escolhida (início do ano ou fim do mês).
- RN-10. **Reservado** = soma dos cofrinhos na posição escolhida.
- RN-11. **Comprometido** = soma das saídas das categorias Financiamento e Renegociações **mais** as faturas de cartão de crédito, **de meses posteriores à posição escolhida**, **em qualquer ano já gerado**. Parcelas que continuam em anos seguintes entram.
- RN-12. **Patrimônio total** = Disponível + Reservado. Não desconta dívidas.
- RN-13. **Saldo livre** = Disponível − Comprometido.
- RN-14. **Entradas** de formas VR e VT pertencem à pessoa dona do benefício.
- RN-15. No detalhamento por item, lançamentos de mesma descrição e mesma categoria são **somados**. Se nenhuma categoria estiver filtrada, mostram-se os 14 maiores itens e os demais agrupados em "Demais itens".
- RN-16. Cada filtro afeta só os números a que se aplica: categoria, por exemplo, não altera o saldo bancário. Categoria, forma de pagamento e cartão **nunca** alteram Disponível, Reservado nem Patrimônio total; esses filtros atuam, por **interseção**, sobre o Comprometido e sobre o Total de saídas. O Saldo livre acompanha o Comprometido filtrado. O Total de entradas só responde aos filtros de responsável, ano e mês.
- RN-17. **Vencida** = conta fixa com situação Pendente e data de vencimento **anterior a hoje**, ou fatura de cartão com vencimento anterior a hoje e não paga. Conta vencida fica com **alerta vermelho** até ser marcada como paga. Conta que vence **hoje** ou nos próximos 3 dias aparece com alerta amarelo "vence em breve".
- RN-18. **Virada de ano.** Ao virar o ano: (a) o saldo final de cada conta e de cada cofrinho do ano anterior vira o saldo inicial do novo; (b) saídas **recorrentes ativas** (sem data final ou com data final no ano novo) são geradas de janeiro em diante, com mesma categoria, descrição, valor, forma de pagamento e dia de vencimento; (c) **parcelas restantes** de compras parceladas já existem e permanecem; (d) lançamentos únicos, entradas e depósitos **não** são copiados. A operação não duplica nada se executada de novo.
- RN-19. **Saldo negativo.** Quando o saldo de uma conta ou de um cofrinho fica negativo, o sistema mostra alerta. O sistema **não permite** lançar saída, depósito em cofrinho ou transferência cuja origem ficaria com saldo negativo, considerando o saldo acumulado até o mês do lançamento. **Exceções:** compras no crédito (o dinheiro só sai no vencimento da fatura) e saídas geradas por recorrência ou parcelamento. Para essas, o sistema apenas alerta.
- RN-20. **Cofrinho compartilhado.** Depósito nele sai da conta informada. Saída paga com ele registra a pessoa informada como responsável, sem alterar nenhuma conta (RN-04).
- RN-21. **Saldo inicial.** Só o primeiro ano tem saldo inicial digitado. Nos anos seguintes ele vem da virada de ano (RN-18).

## 7. Casos de borda

- B-01. Saldo de conta ou de cofrinho **negativo** aparece destacado como alerta e bloqueia novos lançamentos, conforme a RN-19.
- B-02. Parcelas que passam de dezembro são geradas **também nos anos seguintes**, no mês correto de cada uma.
- B-03. Valor zero ou negativo em um lançamento é **recusado**.
- B-04. Excluir um cofrinho com saldo ou com lançamentos é **recusado**; só é permitido desativar. Um cofrinho desativado pode ser **reativado**: volta a aparecer para novos lançamentos, com o mesmo nome, e nenhum saldo muda (saldos são calculados). Reativar um cofrinho que já está ativo não é erro e não muda nada.
- B-05. Desativar uma categoria não altera lançamentos antigos, mas ela deixa de aparecer para novos lançamentos. Uma categoria desativada pode ser **reativada**: volta a aparecer para novos lançamentos, com o mesmo nome, e nenhum saldo muda (saldos são calculados). Reativar uma categoria que já está ativa não é erro e não muda nada. Cartão não entra nesta regra, porque não há desativação de cartão.
- B-06. Excluir um lançamento parcelado ou recorrente pergunta se vale para **só este mês** ou para **este e os próximos**.
- B-07. Transferência de uma pessoa para ela mesma é recusada.
- B-08. Filtros que resultam em zero lançamentos mostram valores zerados e não geram erro.
- B-09. Linha da planilha com descrição vazia ou valor não numérico é ignorada na importação e listada no relatório.
- B-10. Importar a mesma planilha duas vezes não duplica lançamentos.
- B-11. Dia de fechamento ou vencimento maior que o último dia do mês (por exemplo, 31 em fevereiro) vale para o **último dia daquele mês**.
- B-12. Conta fixa em situação "A definir" **não pode ser marcada como paga** até que a forma de pagamento seja definida.
- B-13. Alterar o dia de fechamento ou vencimento de um cartão vale **a partir da próxima fatura**; faturas já fechadas não mudam.
- B-14. Virar o ano duas vezes para o mesmo ano é recusado ou não faz nada, nunca duplica.

## 8. Fora de escopo (nesta versão)

- **Login, senhas e perfis de acesso.** A primeira versão roda sem autenticação, para uso do casal em ambiente privado.
- Integração com bancos (Open Finance) ou leitura de extratos.
- Aplicativo de celular nativo (o front-end deve funcionar bem no navegador do celular).
- Mais de um casal ou mais de 2 pessoas.
- Outras moedas, investimentos e cálculo de rendimentos.
- Notificações fora do sistema (e-mail, push, WhatsApp) para vencimentos.
- Entradas recorrentes: salário e demais entradas são lançados à mão.

## 9. Critérios de aceite

Formato Dado / Quando / Então. Cada critério vira teste automatizado (constituição C-16).

- **CA-01** (RN-03). *Dado* conta da Ari com R$ 1.000,00 e cofrinho "Ari - Guardado" com R$ 0,00, *quando* ela guarda R$ 200,00 no cofrinho, *então* a conta mostra R$ 800,00, o cofrinho R$ 200,00 e o patrimônio do casal continua R$ 1.000,00.
- **CA-02** (RN-04). *Dado* cofrinho "Ari - Dia a dia" com R$ 150,00 e conta da Ari com R$ 500,00, *quando* ela lança uma saída de R$ 50,00 paga com esse cofrinho, *então* o cofrinho mostra R$ 100,00 e a conta continua R$ 500,00.
- **CA-03** (RN-05). *Dado* conta da Ari com R$ 500,00 e conta do Asafe com R$ 500,00, *quando* o Asafe transfere R$ 300,00 para a Ari, *então* a Ari tem R$ 800,00, o Asafe R$ 200,00 e o total do casal segue R$ 1.000,00.
- **CA-04** (RN-01). *Dado* uma saída de R$ 588,56 com forma "A definir", *quando* o painel é filtrado por responsável Ari ou Asafe, *então* essa saída não aparece em nenhum dos dois; filtrando por "Ambos", ela aparece.
- **CA-05** (RF-07). *Dado* uma saída "Mecânica carro" de R$ 612,50 parcelada em 5 vezes a partir de janeiro, *quando* ela é salva, *então* existem lançamentos de R$ 612,50 de janeiro a maio e nenhum em junho.
- **CA-06** (RN-11). *Dado* Financiamento da moto de R$ 588,56 de janeiro a setembro, *quando* a posição dos saldos é "fim de março", *então* o Comprometido inclui as 6 parcelas de abril a setembro (R$ 3.531,36), mais as demais dívidas dos meses seguintes.
- **CA-07** (RN-13). *Dado* Disponível de R$ 2.000,00 e Comprometido de R$ 500,00, *então* o Saldo livre mostra R$ 1.500,00.
- **CA-08** (RN-12). *Dado* contas somando R$ 2.000,00 e cofrinhos somando R$ 400,00, *então* Patrimônio total é R$ 2.400,00.
- **CA-09** (RN-15). *Dado* duas saídas "Mecânica carro" em Veículos, de R$ 612,50 e R$ 176,00, *quando* o painel é filtrado por Veículos no mês de janeiro, *então* o detalhamento mostra um item "Mecânica carro" de R$ 788,50.
- **CA-10** (B-03). *Quando* o usuário tenta lançar uma saída de valor zero, *então* o sistema recusa e informa o motivo.
- **CA-11** (B-04). *Dado* cofrinho com saldo de R$ 10,00, *quando* o usuário tenta excluí-lo, *então* o sistema recusa e oferece desativar.
- **CA-12** (RF-21, C-17). *Dado* a planilha preenchida e cartões **sem** dias de fechamento e vencimento, *quando* ela é importada, *então* os saldos de contas, cofrinhos e o Comprometido do sistema batem com os da planilha, ao centavo.
- **CA-13** (B-10). *Dado* uma planilha já importada, *quando* ela é importada de novo, *então* nenhum lançamento é duplicado.
- **CA-14** (RN-16). *Dado* o painel com o filtro de categoria "Veículos", *então* o Disponível e o Reservado não mudam em relação ao painel sem filtro de categoria.
- **CA-15** (RN-08). *Dado* um cartão da Ari com fechamento no dia 10 e vencimento no dia 17, *quando* ela lança uma compra de R$ 100,00 no dia 10 de março, *então* a compra entra na fatura que fecha em março e vence em 17/03.
- **CA-16** (RN-08). *Dado* o mesmo cartão, *quando* ela lança uma compra de R$ 100,00 no dia 11 de março, *então* a compra entra na fatura que fecha em abril e vence em 17/04.
- **CA-17** (RN-08). *Dado* um cartão com fechamento no dia 25 e vencimento no dia 5, *quando* a fatura que fecha em março é calculada, *então* ela vence em 05/04.
- **CA-18** (RN-08, B-11). *Dado* um cartão com vencimento no dia 31, *quando* a fatura vence em fevereiro de 2027, *então* a data de vencimento é 28/02/2027.
- **CA-19** (RN-17, RF-08). *Dado* uma conta fixa "Internet" com vencimento em 10/01/2027 e situação Pendente, *quando* hoje é 11/01/2027, *então* ela aparece com alerta vermelho; *e quando* ela é marcada como paga, o alerta some.
- **CA-20** (RF-08). *Quando* o usuário cria uma conta fixa sem data de vencimento, *então* o sistema recusa e informa o motivo.
- **CA-21** (RN-19). *Dado* conta do Asafe com R$ 100,00, *quando* ele tenta lançar uma saída de R$ 150,00 por PIX, *então* o sistema recusa e informa que o saldo ficaria negativo.
- **CA-22** (RN-19). *Dado* conta do Asafe com saldo negativo, *então* o sistema mostra alerta de saldo negativo e recusa novas saídas, depósitos e transferências que saiam dessa conta.
- **CA-23** (RN-19). *Dado* conta da Ari com R$ 0,00, *quando* ela lança uma compra de R$ 80,00 no crédito, *então* a compra é aceita e a fatura aparece no Comprometido.
- **CA-24** (RN-18). *Dado* o ano de 2027 com a recorrente "Internet" de R$ 99,90 sem data final e a parcela "Mecânica" que termina em março de 2028, *quando* o usuário vira o ano para 2028, *então* 2028 tem "Internet" de janeiro a dezembro e "Mecânica" até março, e os saldos finais de 2027 são os saldos iniciais de 2028.
- **CA-25** (RN-18, B-14). *Dado* 2028 já criado, *quando* o usuário vira o ano de novo, *então* nenhum lançamento é duplicado.
- **CA-26** (RN-20, RF-13). *Quando* o usuário deposita R$ 100,00 no cofrinho "Compartilhado" sem informar a conta, *então* o sistema recusa; informando "conta da Ari", a conta da Ari diminui R$ 100,00.
- **CA-27** (B-02). *Dado* uma compra parcelada em 12 parcelas de R$ 300,00 a partir de outubro de 2027, *então* existem parcelas de outubro a dezembro de 2027 e de janeiro a setembro de 2028.
- **CA-28** (B-12). *Dado* uma conta fixa com forma "A definir", *quando* o usuário tenta marcá-la como paga, *então* o sistema recusa e pede para definir a forma de pagamento.
- **CA-29** (RN-16). *Dado* o painel com o filtro de forma de pagamento (por exemplo, Boleto), *então* o Disponível, o Reservado e o Patrimônio total não mudam em relação ao painel sem esse filtro, e o Comprometido considera só as dívidas naquela forma de pagamento.
- **CA-30** (RF-01, RF-03, B-04, B-05). *Dado* uma categoria ou um cofrinho desativado, *quando* o usuário o reativa, *então* ele volta a ser oferecido para novos lançamentos, e os saldos e o patrimônio não mudam com a reativação.

## 10. Clarificação — decisões tomadas

Todos os pontos em aberto foram resolvidos (PA-01 a PA-12).

| # | Pergunta | Decisão |
|---|---|---|
| PA-01 | Fatura do cartão | Cada pessoa cadastra o dia de **fechamento** e de **vencimento** do seu cartão. Ver RF-05, RN-08. |
| PA-02 | Anos seguintes | O sistema funciona de 2027 em diante, em todos os anos. Ver RN-18, RN-21, B-02. |
| PA-03 | Saldo negativo | Gera alerta e **não permite lançar saídas** a partir dele. Ver RN-19. |
| PA-04 | Login | **Primeira versão sem login.** Ver seção 3 e seção 8. |
| PA-05 | Vencimento de contas | Contas fixas exigem data de vencimento, têm prazo de pagamento e **alerta vermelho** se vencidas. Ver RF-08, RN-17. |
| PA-06 | Entradas | Lançadas à mão, sem recorrência. Ver RF-09. |
| PA-07 | Cofrinho compartilhado | Exige informar **qual conta** faz a transação. Ver RF-13, RN-20. |
| PA-08 | Virada de ano | Contas que continuam são adicionadas ao ano novo, na mesma estrutura. Ver RF-20, RN-18. |
| PA-09 | Bloqueio de saldo negativo | Vale para saídas, depósitos em cofrinho e transferências. **Não** vale para compras no crédito nem para saídas geradas por recorrência ou parcela. Ver RN-19. |
| PA-10 | Compra no dia do fechamento | Entra na fatura que está fechando. Ver RN-08, CA-15. |
| PA-11 | Alerta "vence em breve" | 3 dias de antecedência. Ver RN-17. |
| PA-12 | Pagamento de fatura | O saldo desconta no mês do vencimento. "Marcar como paga" só tira o alerta vermelho. Ver RN-08, RN-17. |
