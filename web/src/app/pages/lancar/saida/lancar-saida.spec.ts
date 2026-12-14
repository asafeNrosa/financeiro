import { abrirTela, erro400, erro422 } from '../../../testing';
import { LancarSaida } from './lancar-saida';

const URL = '/api/saidas';
const CATEGORIAS = [
  { id: 1, nome: 'Casa', ativa: true },
  { id: 13, nome: 'Alimentação', ativa: true },
];
const CARTOES = [
  { id: 7, nome: 'Nubank', pessoa: 1, diaFechamento: 10, diaVencimento: 17, ativo: true },
  { id: 8, nome: 'Antigo', pessoa: 2, diaFechamento: null, diaVencimento: null, ativo: false },
];
const cofrinho = (id: number, nome: string, titular: number, ativo = true) => ({
  id,
  nome,
  titular,
  objetivo: null,
  saldoInicial: 0,
  meta: 0,
  ativo,
});
const COFRINHOS = [
  cofrinho(1, 'Cofrinho Ari', 1),
  cofrinho(6, 'Compartilhado 1', 3),
  cofrinho(9, 'Parado', 1, false),
];

describe('LancarSaida', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2027-03-05T15:00:00Z') });
  });
  afterEach(() => vi.useRealTimers());

  function abrir() {
    const tela = abrirTela(LancarSaida);
    tela.responder('GET', '/api/categorias?ativas=true', CATEGORIAS);
    tela.responder('GET', '/api/cartoes', CARTOES);
    tela.responder('GET', '/api/cofrinhos', COFRINHOS);
    return tela;
  }

  function preencher(tela: ReturnType<typeof abrir>, forma: string) {
    tela.digitar('Valor (R$)', '50,00');
    tela.digitar('Descrição', 'Mercado');
    tela.escolher('Categoria', 'Alimentação');
    tela.escolher('Forma de pagamento', forma);
  }

  const comum = { data: '2027-03-05', categoriaId: 13, descricao: 'Mercado', valor: 50 };
  const saida = { ...comum, faturaVencimento: null };

  it('T42_SaidaUnica_ComDataDeHoje_LancaConfirmaEPreparaAProxima', () => {
    const tela = abrir();
    expect(tela.foco()).toBe('Valor (R$)');
    expect(tela.valor('Data')).toBe('05/03/2027');
    preencher(tela, 'PIX Asafe');
    tela.digitar('Data', '04/03/2027');
    tela.clicar('Lançar saída');

    const gravada = { ...saida, data: '2027-03-04' };
    expect(tela.responder('POST', URL, gravada, 201)).toEqual({
      ...comum,
      data: '2027-03-04',
      forma: 1,
      pessoa: 2,
    });
    expect(tela.texto()).toContain('Saída lançada: Mercado, R$ 50,00, em 04/03/2027.');
    expect(tela.foco()).toBe('Valor (R$)');
    expect(tela.valor('Valor (R$)')).toBe('');
    expect(tela.valor('Descrição')).toBe('');
    expect(tela.escolhido('Categoria')).toBe('Escolha…');
    expect(tela.valor('Data')).toBe('04/03/2027');
    expect(tela.escolhido('Forma de pagamento')).toBe('PIX Asafe');
  });

  it('T42_Formas_TrazemPessoasCofrinhosAtivosEADefinir', () => {
    expect(abrir().opcoes('Forma de pagamento')).toEqual([
      'Escolha…',
      'PIX Ari',
      'PIX Asafe',
      'Débito Ari',
      'Débito Asafe',
      'Crédito',
      'VR Ari',
      'VR Asafe',
      'VT Ari',
      'VT Asafe',
      'Dinheiro',
      'Boleto / Débito automático',
      'A definir',
      'Cofrinho Ari',
      'Compartilhado 1',
    ]);
  });

  it.each([
    ['A definir', { forma: 9 }],
    ['Dinheiro', { forma: 6 }],
    ['Boleto / Débito automático', { forma: 7 }],
    ['VR Ari', { forma: 4, pessoa: 1 }],
    ['Cofrinho Ari', { forma: 8, cofrinhoId: 1 }],
  ])('T42_Forma_%s_EnviaSoOsCamposDela', (nome, campos) => {
    const tela = abrir();
    preencher(tela, nome);
    tela.clicar('Lançar saída');

    expect(tela.responder('POST', URL, saida, 201)).toEqual({ ...comum, ...campos });
  });

  it('T42_Credito_PedeOCartaoAtivo_EConfirmaOVencimentoDaFatura', () => {
    const tela = abrir();
    expect(tela.existeCampo('Cartão')).toBe(false);
    preencher(tela, 'Crédito');
    expect(tela.opcoes('Cartão')).toEqual(['Escolha…', 'Nubank (Ari)']);
    tela.escolher('Cartão', 'Nubank (Ari)');
    tela.clicar('Lançar saída');

    const noCredito = { ...saida, faturaVencimento: '2027-03-17' };
    expect(tela.responder('POST', URL, noCredito, 201)).toEqual({
      ...comum,
      forma: 3,
      cartaoId: 7,
    });
    expect(tela.texto()).toContain('A fatura vence em 17/03/2027.');
    expect(tela.escolhido('Cartão')).toBe('Nubank (Ari)');
  });

  it('T42_TrocarDeCreditoParaPix_NaoEnviaOCartaoEscondido', () => {
    const tela = abrir();
    preencher(tela, 'Crédito');
    tela.escolher('Cartão', 'Nubank (Ari)');
    tela.escolher('Forma de pagamento', 'PIX Ari');
    tela.clicar('Lançar saída');

    expect(tela.responder('POST', URL, saida, 201)).toEqual({ ...comum, forma: 1, pessoa: 1 });
  });

  it('T42_CofrinhoCompartilhado_PedeQuemPagou', () => {
    const tela = abrir();
    preencher(tela, 'Compartilhado 1');
    tela.clicar('Lançar saída');
    const recusa = erro400('pessoaCofrinho', 'Informe qual pessoa está pagando.');
    expect(tela.responder('POST', URL, recusa, 400)).toMatchObject({ pessoaCofrinho: null });
    expect(tela.erro('Quem pagou')).toBe('Informe qual pessoa está pagando.');

    tela.escolher('Quem pagou', 'Asafe');
    tela.clicar('Lançar saída');
    expect(tela.responder('POST', URL, saida, 201)).toEqual({
      ...comum,
      forma: 8,
      cofrinhoId: 6,
      pessoaCofrinho: 2,
    });
  });

  it('T42_Recorrente_EnviaVencimentoEFim_EConfirmaOPeriodoGerado', () => {
    const tela = abrir();
    expect(tela.existeCampo('Vencimento')).toBe(false);
    preencher(tela, 'A definir');
    tela.escolher('Repetição', 'Recorrente (todo mês)');
    expect(tela.valor('Valor de cada mês (R$)')).toBe('50,00');
    expect(tela.texto()).toContain('o primeiro mês é o do campo Data');
    tela.digitar('Vencimento', '10/03/2027');
    tela.digitar('Último mês (opcional)', '30/04/2027');
    tela.clicar('Lançar saída');

    const serie = {
      descricao: 'Mercado',
      valor: 50,
      saidas: [
        { ...saida, data: '2027-03-10' },
        { ...saida, data: '2027-04-10' },
      ],
    };
    expect(tela.responder('POST', URL, serie, 201)).toEqual({
      ...comum,
      forma: 9,
      vencimento: '2027-03-10',
      recorrencia: { tipo: 'mensal', fim: '2027-04-30' },
    });
    expect(tela.texto()).toContain(
      'Série lançada: Mercado, 2 lançamentos de R$ 50,00, de 10/03/2027 a 10/04/2027.',
    );
    expect(tela.escolhido('Repetição')).toBe('Única');
  });

  it('T42_SerieNoCredito_NaoPedeVencimento_EnviaADataDaCompra_EConfirmaAPrimeiraFatura', () => {
    const tela = abrir();
    preencher(tela, 'Crédito');
    tela.escolher('Cartão', 'Nubank (Ari)');
    tela.escolher('Repetição', 'Parcelada');
    expect(tela.existeCampo('Vencimento')).toBe(false);
    tela.digitar('Número de parcelas', '2');
    tela.clicar('Lançar saída');

    const serie = {
      descricao: 'Mercado',
      valor: 50,
      saidas: [
        { ...saida, faturaVencimento: '2027-03-17' },
        { ...saida, data: '2027-04-05', faturaVencimento: '2027-04-17' },
      ],
    };
    expect(tela.responder('POST', URL, serie, 201)).toEqual({
      ...comum,
      forma: 3,
      cartaoId: 7,
      vencimento: '2027-03-05',
      parcelas: 2,
    });
    expect(tela.texto()).toContain(
      '2 lançamentos de R$ 50,00, de 05/03/2027 a 05/04/2027. A primeira fatura vence em 17/03/2027.',
    );
  });

  it('T42_RecorrenteNoCredito_IgnoraOVencimentoDigitadoAntes_QueVoltaEmOutraForma', () => {
    const tela = abrir();
    preencher(tela, 'A definir');
    tela.escolher('Repetição', 'Recorrente (todo mês)');
    tela.digitar('Vencimento', '20/03/2027');
    tela.escolher('Forma de pagamento', 'Crédito');
    tela.escolher('Cartão', 'Nubank (Ari)');
    expect(tela.existeCampo('Vencimento')).toBe(false);
    tela.clicar('Lançar saída');

    expect(tela.responder('POST', URL, erro422('Recusado.'), 422)).toEqual({
      ...comum,
      forma: 3,
      cartaoId: 7,
      vencimento: '2027-03-05',
      recorrencia: { tipo: 'mensal', fim: null },
    });
    tela.escolher('Forma de pagamento', 'PIX Ari');
    expect(tela.valor('Vencimento')).toBe('20/03/2027');
  });

  it('T42_SerieNoCredito_SemData_MostraOErroNaData', () => {
    const tela = abrir();
    preencher(tela, 'Crédito');
    tela.escolher('Repetição', 'Parcelada');
    tela.digitar('Data', '');
    tela.clicar('Lançar saída');

    const recusa = {
      ...erro400('data', 'Informe a data.'),
      errors: { data: ['Informe a data.'], vencimento: ['Conta fixa exige a data de vencimento.'] },
    };
    expect(tela.responder('POST', URL, recusa, 400)).toMatchObject({
      data: null,
      vencimento: null,
    });
    expect(tela.erro('Data')).toBe('Informe a data.');
    expect(tela.foco()).toBe('Data');
  });

  it('T42_CA20_ParceladaSemVencimento_MostraO400NoCampo', () => {
    const tela = abrir();
    preencher(tela, 'A definir');
    tela.escolher('Repetição', 'Parcelada');
    tela.digitar('Número de parcelas', '5');
    tela.clicar('Lançar saída');

    const mensagem = 'Conta fixa (recorrente ou parcelada) exige a data de vencimento.';
    expect(tela.responder('POST', URL, erro400('vencimento', mensagem), 400)).toEqual({
      ...comum,
      forma: 9,
      vencimento: null,
      parcelas: 5,
    });
    expect(tela.erro('Vencimento')).toBe(mensagem);
    expect(tela.foco()).toBe('Vencimento');
  });

  it('T42_SaldoNegativo_MostraO422NoTopoComFoco_EMantemODigitado', () => {
    const tela = abrir();
    preencher(tela, 'PIX Asafe');
    tela.clicar('Lançar saída');
    const mensagem = 'Lançamento recusado: o saldo da conta de Asafe ficaria negativo.';
    tela.responder('POST', URL, erro422(mensagem), 422);

    expect(tela.aviso()).toBe(mensagem);
    expect(tela.foco()).toBe(mensagem);
    expect(tela.valor('Valor (R$)')).toBe('50,00');
    expect(tela.valor('Descrição')).toBe('Mercado');
    expect(tela.texto()).not.toContain('Saída lançada');
  });

  it('T42_ErroNaPessoa_ApareceNaForma_QueEOCampoQueADefine', () => {
    const tela = abrir();
    preencher(tela, 'PIX Asafe');
    tela.clicar('Lançar saída');
    tela.responder('POST', URL, erro400('pessoa', 'Informe a pessoa.'), 400);

    expect(tela.erro('Forma de pagamento')).toBe('Informe a pessoa.');
  });

  it('T42_DataQueNaoExiste_NaoEEnviada_EOFocoVaiParaOCampo', () => {
    const tela = abrir();
    preencher(tela, 'A definir');
    tela.digitar('Data', '31/02/2027');
    tela.clicar('Lançar saída');

    tela.http.expectNone(URL);
    expect(tela.erro('Data')).toBe('Digite uma data que exista, como 05/03/2027.');
    expect(tela.foco()).toBe('Data');
  });

  it('T42_NovoEnvio_ApagaAConfirmacaoAnterior', () => {
    const tela = abrir();
    preencher(tela, 'A definir');
    tela.clicar('Lançar saída');
    tela.responder('POST', URL, saida, 201);
    tela.clicar('Lançar saída');
    tela.responder('POST', URL, erro400('valor', 'Informe o valor.'), 400);

    expect(tela.texto()).not.toContain('Saída lançada');
    expect(tela.erro('Valor (R$)')).toBe('Informe o valor.');
  });

  it('T42_ListasNaoCarregam_AvisaEDeixaTentarDeNovo', () => {
    const tela = abrirTela(LancarSaida);
    tela.responder('GET', '/api/cartoes', CARTOES);
    tela.responder('GET', '/api/cofrinhos', COFRINHOS);
    tela.responder('GET', '/api/categorias?ativas=true', null, 502);
    expect(tela.aviso()).toContain('O servidor não respondeu');

    tela.clicar('Tentar de novo');
    tela.responder('GET', '/api/categorias?ativas=true', CATEGORIAS);
    tela.responder('GET', '/api/cartoes', []);
    tela.responder('GET', '/api/cofrinhos', []);
    tela.escolher('Forma de pagamento', 'Crédito');
    expect(tela.texto()).toContain('Nenhum cartão cadastrado.');
  });
});
