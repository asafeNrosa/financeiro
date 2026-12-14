import { abrirPagina, erro404, erro422 } from '../../../testing';
import { CARTOES, CATEGORIAS, alertaDaFatura } from '../dados-de-teste';

const MARCO = '/api/cartoes/7/faturas?ano=2027&mes=3';
const PAGAR = '/api/cartoes/7/faturas/2027-03/pagar';
const compra = {
  id: 1,
  data: '2027-03-05',
  descricao: 'Pneu',
  categoriaId: 2,
  valor: 1234.5,
  faturaVencimento: '2027-03-17',
  serieId: 4,
  numeroParcela: 1,
};
const fatura = {
  cartaoId: 7,
  mesReferencia: '2027-03-01',
  // Diferente da soma das compras, para provar que a tela mostra o total da API.
  total: 2000,
  fechamento: '2027-03-10',
  vencimento: '2027-03-17',
  paga: false,
  dataPagamento: null,
  compras: [
    compra,
    { ...compra, id: 2, descricao: 'Streaming', categoriaId: 1, valor: 40, numeroParcela: null },
    {
      ...compra,
      id: 3,
      descricao: 'Vaso',
      categoriaId: 1,
      valor: 60,
      serieId: null,
      numeroParcela: null,
    },
  ],
};

describe('Faturas', () => {
  async function abrir(
    faturas: object[] = [fatura],
    alertas: object[] = [alertaDaFatura('vencida', 7, '2027-03-01')],
    endereco = '/contas/faturas?cartao=7&ano=2027&mes=3',
    consulta = MARCO,
  ) {
    const tela = await abrirPagina(endereco);
    tela.responder('GET', '/api/alertas', alertas);
    tela.responder('GET', '/api/cartoes', CARTOES);
    tela.responder('GET', '/api/categorias', CATEGORIAS);
    tela.responder('GET', consulta, faturas);
    return tela;
  }

  it('T43_RF18_Fatura_MostraTotalFechamentoVencimentoEItens_ComoAApiDevolve', async () => {
    const tela = await abrir();

    expect(tela.escolhido('Cartão')).toBe('Nubank (Ari)');
    expect(tela.texto()).toContain('Fatura de março de 2027');
    expect(tela.partes('dl > div')).toEqual([
      'Total | R$ 2.000,00',
      'Fechamento | 10/03/2027',
      'Vencimento | 17/03/2027',
      'Situação | Pendente Vencida',
    ]);
    expect(tela.classes('section', 'Total')).toContain('vencida');
    expect(tela.linhas()).toEqual([
      '05/03/2027 | Pneu Parcela 1 | Veículos | R$ 1.234,50',
      '05/03/2027 | Streaming Recorrente | Casa | R$ 40,00',
      '05/03/2027 | Vaso | Casa | R$ 60,00',
    ]);
  });

  it('T43_PA12_PagarAFatura_TiraOAlerta_EDizQueOSaldoNaoMuda', async () => {
    const tela = await abrir();
    expect(tela.texto()).toContain('Marcar como paga não muda o saldo');
    tela.clicar('Marcar fatura como paga');
    tela.http.expectNone(PAGAR);
    expect(tela.texto()).toContain('Marcar a fatura de março de 2027 como paga?');
    expect(tela.texto()).toContain('O saldo não muda.');

    tela.digitar('Data do pagamento', '18032027');
    tela.clicar('Confirmar pagamento');
    const paga = { ...fatura, paga: true, dataPagamento: '2027-03-18' };
    expect(tela.responder('POST', PAGAR, paga)).toEqual({ dataPagamento: '2027-03-18' });
    tela.responder('GET', '/api/alertas', []);
    tela.responder('GET', MARCO, [paga]);

    expect(tela.texto()).toContain('Nenhum alerta.');
    expect(tela.texto()).toContain('Situação Paga em 18/03/2027');
    expect(tela.texto()).toContain(
      'Fatura de março de 2027 do cartão "Nubank" marcada como paga em 18/03/2027. O saldo não mudou.',
    );
    expect(tela.classes('section', 'Total')).not.toContain('vencida');
    expect(tela.botao('Marcar fatura como paga')).toBeUndefined();
  });

  it('T43_PagarFaturaRecusada_MostraO422DaApi', async () => {
    const tela = await abrir();
    tela.clicar('Marcar fatura como paga');
    tela.clicar('Confirmar pagamento');
    const mensagem = 'Não há compras nesta fatura: não há o que pagar.';
    tela.responder('POST', PAGAR, erro422(mensagem), 422);

    expect(tela.aviso()).toBe(mensagem);
    expect(tela.texto()).toContain('Situação Pendente');
  });

  it('T43_D10_CartaoSemDias_MostraAFaturaSemInventarDatas', async () => {
    const semDias = { ...fatura, cartaoId: 8, fechamento: null, vencimento: null };
    const tela = await abrir(
      [semDias],
      [],
      '/contas/faturas?cartao=8&ano=2027&mes=3',
      '/api/cartoes/8/faturas?ano=2027&mes=3',
    );

    expect(tela.partes('dl > div').slice(1, 3)).toEqual([
      'Fechamento | Não informado',
      'Vencimento | Não informado',
    ]);
    expect(tela.texto()).toContain('a fatura não gera alerta');
    expect(tela.linhas()).toHaveLength(3);
    expect(tela.botao('Marcar fatura como paga')).toBeDefined();
  });

  it('T43_EscolherOCartao_MantemOMes_ETrocarOMesMantemOCartao', async () => {
    const tela = await abrir();
    expect(tela.opcoes('Cartão')).toEqual([
      'Nubank (Ari)',
      'Inter (Asafe)',
      'Antigo (Asafe) · desativado',
    ]);
    tela.escolher('Cartão', 'Inter (Asafe)');
    await tela.esperar();
    expect(tela.endereco()).toBe('/contas/faturas?cartao=8&ano=2027&mes=3');
    expect(tela.linhas()).toEqual([]);
    tela.responder('GET', '/api/cartoes/8/faturas?ano=2027&mes=3', []);
    expect(tela.texto()).toContain('Nenhuma compra neste cartão');

    await tela.seguir('Próximo mês ›');
    expect(tela.endereco()).toBe('/contas/faturas?cartao=8&ano=2027&mes=4');
    tela.responder('GET', '/api/cartoes/8/faturas?ano=2027&mes=4', []);
    expect(tela.texto()).toContain('Fatura de abril de 2027');
  });

  it('T43_SemCartaoNoEndereco_AbreOPrimeiroAtivo', async () => {
    const tela = await abrir([], [], '/contas/faturas?ano=2027&mes=3');

    expect(tela.escolhido('Cartão')).toBe('Nubank (Ari)');
  });

  it('T43_ErroAoListar_MostraOTextoDaApi', async () => {
    const tela = await abrirPagina('/contas/faturas?cartao=7&ano=2027&mes=3');
    tela.responder('GET', '/api/cartoes', CARTOES);
    tela.responder('GET', '/api/categorias', CATEGORIAS);
    tela.responder('GET', MARCO, erro404('O cartão informado não existe.'), 404);

    expect(tela.aviso()).toBe('O cartão informado não existe.');
  });

  it('T43_SemCartaoCadastrado_LevaAoCadastro', async () => {
    const tela = await abrirPagina('/contas/faturas');
    tela.responder('GET', '/api/cartoes', []);
    tela.responder('GET', '/api/categorias', CATEGORIAS);

    expect(tela.texto()).toContain('Nenhum cartão cadastrado. Cadastrar um cartão');
  });
});
