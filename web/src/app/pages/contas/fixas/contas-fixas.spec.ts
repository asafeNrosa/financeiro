import { hoje } from '../../../core/datas';
import { abrirPagina, erro400, erro404, erro422 } from '../../../testing';
import { CARTOES, alertaDaConta, alertaDaFatura, alertaDeSaldo } from '../dados-de-teste';

const LISTA = '/api/saidas?ano=2027&mes=1';
const internet = {
  id: 101,
  data: '2027-01-10',
  categoriaId: 1,
  descricao: 'Internet',
  valor: 1099.9,
  forma: 1,
  pessoa: 2,
  cartaoId: null,
  cofrinhoId: null,
  pessoaCofrinho: null,
  vencimento: '2027-01-10',
  situacao: 1,
  dataPagamento: null,
  faturaReferencia: null,
  faturaVencimento: null,
  serieId: 5,
  numeroParcela: null,
  responsavel: 2,
};
const luz = {
  ...internet,
  id: 102,
  descricao: 'Luz',
  forma: 9,
  pessoa: null,
  vencimento: '2027-01-13',
};
const aluguel = { ...internet, id: 103, descricao: 'Aluguel', vencimento: '2027-01-21' };
const PAGAR_INTERNET = 'Marcar como paga "Internet" de 10/01/2027';
const PAGAR_LUZ = 'Marcar como paga "Luz" de 13/01/2027';

describe('ContasFixas', () => {
  async function abrir(
    saidas: object[] = [internet, luz, aluguel],
    alertas: object[] = [
      alertaDaConta('vencida', 101, '2027-01-10'),
      alertaDaConta('vence-em-breve', 102, '2027-01-13'),
    ],
  ) {
    const tela = await abrirPagina('/contas?ano=2027&mes=1');
    const responderLista = (lista: object[], url = LISTA) => {
      tela.responder('GET', url, lista);
      tela.responder('GET', '/api/cartoes', CARTOES);
      tela.responder('GET', '/api/cofrinhos', []);
    };
    const responderAlertas = (lista: object[]) => tela.responder('GET', '/api/alertas', lista);
    responderAlertas(alertas);
    responderLista(saidas);
    return { ...tela, responderLista, responderAlertas };
  }

  it('CA19_ContaVencida_ApareceEmVermelho_EAoPagarOAlertaSome', async () => {
    const tela = await abrir([internet], [alertaDaConta('vencida', 101, '2027-01-10')]);
    expect(tela.classes('li', 'Mensagem da API sobre a conta 101.')).toContain('vencida');
    expect(tela.classes('tbody tr', 'Internet')).toContain('vencida');
    expect(tela.linhas()).toEqual([
      '10/01/2027 | Internet | PIX Asafe | R$ 1.099,90 | Pendente Vencida | Marcar como paga',
    ]);

    tela.clicar(PAGAR_INTERNET);
    tela.digitar('Data do pagamento', '11/01/2027');
    tela.clicar('Confirmar pagamento');
    const paga = { ...internet, situacao: 2, dataPagamento: '2027-01-11' };
    expect(tela.responder('POST', '/api/saidas/101/pagar', paga)).toEqual({
      dataPagamento: '2027-01-11',
    });
    tela.responderAlertas([]);
    tela.responderLista([paga]);

    expect(tela.texto()).toContain('Nenhum alerta.');
    expect(tela.texto()).not.toContain('Vencida');
    expect(tela.classes('tbody tr', 'Internet')).toEqual([]);
    expect(tela.linhas()).toEqual([
      '10/01/2027 | Internet | PIX Asafe | R$ 1.099,90 | Paga em 11/01/2027 | ',
    ]);
    expect(tela.texto()).toContain(
      'Conta "Internet" de 10/01/2027 marcada como paga em 11/01/2027.',
    );
  });

  it('T43_CadaConta_TemACorDoAlertaDaApi_ESemAlertaFicaSemCor', async () => {
    const tela = await abrir();

    expect(tela.classes('tbody tr', 'Internet')).toEqual(['vencida']);
    expect(tela.classes('tbody tr', 'Luz')).toEqual(['vence-em-breve']);
    expect(tela.classes('tbody tr', 'Aluguel')).toEqual([]);
    expect(tela.linhas()[1]).toContain('Pendente Vence em breve');
  });

  it('T43_D04_AClassificacaoEDaApi_MesmoComVencimentoAntigo', async () => {
    const antiga = { ...internet, data: '2001-01-10', vencimento: '2001-01-10' };
    const tela = await abrir([antiga], []);

    expect(tela.classes('tbody tr', 'Internet')).toEqual([]);
    expect(tela.texto()).not.toContain('Vencida');
  });

  it('T43_Quadro_MostraOsTresTiposNaOrdemDaApi_ELevaAContaEAFatura', async () => {
    const tela = await abrir(
      [],
      [
        alertaDaConta('vencida', 90, '2026-12-05'),
        alertaDaFatura('vence-em-breve', 7, '2027-02-01'),
        alertaDeSaldo,
      ],
    );
    expect(tela.partes('li')).toEqual([
      'Vencida | Mensagem da API sobre a conta 90. | Ver contas de dezembro de 2026',
      'Vence em breve | Mensagem da API sobre a fatura do cartão 7. | Ver fatura de fevereiro de 2027',
      'Saldo negativo | O saldo da conta de Asafe está negativo.',
    ]);
    expect(tela.classes('li', 'Asafe está negativo')).toEqual(['saldo-negativo']);

    await tela.seguir('Ver contas de dezembro de 2026');
    expect(tela.endereco()).toBe('/contas/fixas?ano=2026&mes=12');
    tela.responderLista([], '/api/saidas?ano=2026&mes=12');

    await tela.seguir('Ver fatura de fevereiro de 2027');
    expect(tela.endereco()).toBe('/contas/faturas?ano=2027&mes=2&cartao=7');
  });

  it('T43_FalhaNosAlertas_MostraOErro_EPermiteTentarDeNovo', async () => {
    const tela = await abrirPagina('/contas?ano=2027&mes=1');
    tela.responder('GET', '/api/alertas', null, 500);
    expect(tela.aviso()).toContain('O servidor não respondeu como esperado.');
    expect(tela.texto()).not.toContain('Nenhum alerta.');

    tela.clicar('Tentar de novo os alertas');
    tela.responder('GET', '/api/alertas', []);
    expect(tela.texto()).toContain('Nenhum alerta.');
  });

  it('T43_FalhaNosAlertasDepoisDePagar_NaoDeixaOAlertaAntigo', async () => {
    const tela = await abrir();
    tela.clicar(PAGAR_INTERNET);
    tela.clicar('Confirmar pagamento');
    tela.responder('POST', '/api/saidas/101/pagar', { ...internet, situacao: 2 });
    tela.responder('GET', '/api/alertas', null, 500);

    expect(tela.texto()).not.toContain('Mensagem da API');
    expect(tela.classes('tbody tr', 'Internet')).toEqual([]);
  });

  it('T43_B12_CA28_ContaADefinir_MostraO422DaApiJuntoDaConta', async () => {
    const tela = await abrir();
    tela.clicar(PAGAR_LUZ);
    tela.clicar('Confirmar pagamento');
    const mensagem = 'Defina a forma de pagamento da conta antes de marcá-la como paga.';
    tela.responder('POST', '/api/saidas/102/pagar', erro422(mensagem), 422);

    expect(tela.foco()).toBe(mensagem);
    const linhas = tela.linhas();
    expect(linhas[1]).toContain('| A definir |');
    expect(linhas[1]).toContain('Pendente Vence em breve');
    expect(linhas[2]).toContain(mensagem);
    expect(tela.http.match(() => true)).toEqual([]);
  });

  it('T43_ErroDeContaExcluida_MostraO404DaApi', async () => {
    const tela = await abrir();
    tela.clicar(PAGAR_INTERNET);
    tela.clicar('Confirmar pagamento');
    tela.responder('POST', '/api/saidas/101/pagar', erro404('A saída informada não existe.'), 404);

    expect(tela.aviso()).toBe('A saída informada não existe.');
  });

  it('T43_DataDoPagamento_SugereHoje_EOErro400ApareceNoCampo', async () => {
    const tela = await abrir();
    tela.clicar(PAGAR_INTERNET);
    expect(tela.foco()).toBe('Data do pagamento');
    expect(tela.valor('Data do pagamento')).toBe(hoje());

    tela.digitar('Data do pagamento', '31/02/2027');
    tela.clicar('Confirmar pagamento');
    expect(tela.erro('Data do pagamento')).toContain('Digite uma data que exista');
    tela.http.expectNone('/api/saidas/101/pagar');

    tela.digitar('Data do pagamento', '');
    tela.clicar('Confirmar pagamento');
    const recusa = erro400('dataPagamento', 'Informe a data do pagamento.');
    expect(tela.responder('POST', '/api/saidas/101/pagar', recusa, 400)).toEqual({
      dataPagamento: null,
    });
    expect(tela.erro('Data do pagamento')).toBe('Informe a data do pagamento.');
  });

  it('T43_Cancelar_FechaSemChamarAApi_ELiberaAsOutrasContas', async () => {
    const tela = await abrir();
    tela.clicar(PAGAR_INTERNET);
    expect(tela.botao(PAGAR_LUZ)!.disabled).toBe(true);
    tela.clicar('Cancelar');

    expect(tela.http.match(() => true)).toEqual([]);
    expect(tela.botao(PAGAR_LUZ)!.disabled).toBe(false);
  });

  it('T43_Lista_SoTemSaidasComVencimento_ECreditoEAvulsaNaoTemBotao', async () => {
    const mercado = { ...internet, id: 1, descricao: 'Mercado', vencimento: null, serieId: null };
    const avulsa = { ...internet, id: 2, descricao: 'IPVA', serieId: null };
    const pneu = {
      ...internet,
      id: 3,
      descricao: 'Pneu',
      forma: 3,
      pessoa: 1,
      cartaoId: 7,
      numeroParcela: 2,
      faturaReferencia: '2027-02-01',
      faturaVencimento: '2027-02-17',
    };
    const tela = await abrir([mercado, avulsa, pneu], []);

    expect(tela.linhas()).toEqual([
      '10/01/2027 | IPVA | PIX Asafe | R$ 1.099,90 | Avulsa, sem situação | ',
      '17/02/2027 | Pneu Parcela 2 | Crédito: Nubank (Ari) | R$ 1.099,90 | Na fatura do cartão | ',
    ]);
    await tela.seguir('Na fatura do cartão');
    expect(tela.endereco()).toBe('/contas/faturas?cartao=7&ano=2027&mes=2');
  });

  it('T43_MesSemContas_Avisa', async () => {
    expect((await abrir([], [])).linhas()).toEqual(['Nenhuma conta com vencimento neste mês.']);
  });
});
