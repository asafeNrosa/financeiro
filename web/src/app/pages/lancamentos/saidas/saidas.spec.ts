import { abrirTela, erro400, erro422 } from '../../../testing';
import { Saidas } from './saidas';

const LISTA = '/api/saidas?ano=2027&mes=3';
const CATEGORIAS = [
  { id: 1, nome: 'Casa', ativa: true },
  { id: 13, nome: 'Alimentação', ativa: true },
  { id: 20, nome: 'Antiga', ativa: false },
  { id: 21, nome: 'Outra antiga', ativa: false },
];
const CARTOES = [
  { id: 7, nome: 'Nubank', pessoa: 1, diaFechamento: 10, diaVencimento: 17, ativo: true },
];
const COFRINHOS = [
  { id: 6, nome: 'Juntos', titular: 3, objetivo: null, saldoInicial: 0, meta: 0, ativo: true },
  { id: 9, nome: 'Parado', titular: 1, objetivo: null, saldoInicial: 0, meta: 0, ativo: false },
];
const mercado = {
  id: 100,
  data: '2027-03-05',
  categoriaId: 13,
  descricao: 'Mercado',
  valor: 1234.5,
  forma: 1,
  pessoa: 2,
  cartaoId: null,
  cofrinhoId: null,
  pessoaCofrinho: null,
  vencimento: null,
  faturaVencimento: null,
  serieId: null,
  numeroParcela: null,
  responsavel: 2,
};
const internet = {
  ...mercado,
  id: 101,
  data: '2027-03-10',
  categoriaId: 1,
  descricao: 'Internet',
  valor: 99.9,
  forma: 9,
  pessoa: null,
  responsavel: null,
  vencimento: '2027-03-10',
  serieId: 5,
};
const CORPO_DO_MERCADO = {
  data: '2027-03-05',
  categoriaId: 13,
  descricao: 'Mercado',
  valor: 1234.5,
  forma: 1,
  pessoa: 2,
};

describe('Saidas', () => {
  function abrir(saidas: object[] = [mercado, internet]) {
    const tela = abrirTela(Saidas, { ano: '2027', mes: '3' });
    const responderLista = (lista: object[], url = LISTA) => {
      tela.responder('GET', url, lista);
      responderCadastros();
    };
    const responderCadastros = () => {
      tela.responder('GET', '/api/categorias', CATEGORIAS);
      tela.responder('GET', '/api/cartoes', CARTOES);
      tela.responder('GET', '/api/cofrinhos', COFRINHOS);
    };
    responderLista(saidas);
    return {
      ...tela,
      responderLista,
      editar: (nome: string) => {
        tela.clicar(`Editar ${nome}`);
        responderCadastros();
      },
    };
  }

  it('T42A_Lista_MostraOQueAApiDevolve_NaOrdemDela_SemTotal', () => {
    const tela = abrir([
      mercado,
      internet,
      {
        ...mercado,
        id: 102,
        data: '2027-03-11',
        descricao: 'Pneu',
        forma: 3,
        pessoa: 1,
        cartaoId: 7,
        responsavel: 1,
        serieId: 8,
        numeroParcela: 2,
      },
      {
        ...mercado,
        id: 103,
        data: '2027-03-12',
        descricao: 'Pizza',
        forma: 8,
        pessoa: null,
        cofrinhoId: 6,
        pessoaCofrinho: 2,
      },
    ]);

    expect(tela.linhas()).toEqual([
      '05/03/2027 | Mercado | Alimentação | PIX Asafe | Asafe | R$ 1.234,50 | Editar Excluir',
      '10/03/2027 | Internet Recorrente | Casa | A definir | — | R$ 99,90 | Editar Excluir',
      '11/03/2027 | Pneu Parcela 2 | Alimentação | Crédito: Nubank (Ari) | Ari | R$ 1.234,50 | Editar Excluir',
      '12/03/2027 | Pizza | Alimentação | Juntos | Asafe | R$ 1.234,50 | Editar Excluir',
    ]);
    expect(tela.texto().toLowerCase()).not.toContain('total');
  });

  it('T42A_MesSemLancamentos_AvisaSemErro', () => {
    expect(abrir([]).linhas()).toEqual(['Nenhum lançamento neste mês.']);
  });

  it('T42A_EditarSaida_VemPreenchida_EMudaCategoriaEValor', () => {
    const tela = abrir();
    tela.editar('"Mercado" de 05/03/2027');
    expect(tela.valor('Valor (R$)')).toBe('1.234,50');
    expect(tela.valor('Descrição')).toBe('Mercado');
    expect(tela.escolhido('Categoria')).toBe('Alimentação');
    expect(tela.escolhido('Forma de pagamento')).toBe('PIX Asafe');
    expect(tela.valor('Data')).toBe('05/03/2027');
    expect(tela.existeCampo('Repetição')).toBe(false);
    expect(tela.existeCampo('O que mudar')).toBe(false);

    tela.escolher('Categoria', 'Casa');
    tela.digitar('Valor (R$)', '80,00');
    tela.clicar('Salvar');

    const editada = { ...mercado, categoriaId: 1, valor: 80 };
    expect(tela.responder('PUT', '/api/saidas/100', editada)).toEqual({
      ...CORPO_DO_MERCADO,
      categoriaId: 1,
      valor: 80,
    });
    tela.responderLista([editada, internet]);
    expect(tela.texto()).toContain('Saída salva: Mercado, R$ 80,00, em 05/03/2027.');
    expect(tela.linhas()[0]).toContain('| Casa | PIX Asafe | Asafe | R$ 80,00 |');
    expect(tela.botao('Salvar')).toBeUndefined();
  });

  it('T42A_EdicaoComSaldoNegativo_MostraO422_EMantemODigitado', () => {
    const tela = abrir();
    tela.editar('"Mercado" de 05/03/2027');
    tela.digitar('Valor (R$)', '9.999,00');
    tela.clicar('Salvar');
    const mensagem = 'Lançamento recusado: o saldo da conta de Asafe ficaria negativo.';
    tela.responder('PUT', '/api/saidas/100', erro422(mensagem), 422);

    expect(tela.aviso()).toBe(mensagem);
    expect(tela.foco()).toBe(mensagem);
    expect(tela.valor('Valor (R$)')).toBe('9.999,00');
    expect(tela.linhas()[0]).toContain('R$ 1.234,50');
  });

  it('T42A_EdicaoComValorZero_MostraO400NoCampo', () => {
    const tela = abrir();
    tela.editar('"Mercado" de 05/03/2027');
    tela.digitar('Valor (R$)', '0');
    tela.clicar('Salvar');
    const recusa = erro400('valor', 'O valor deve ser maior que zero.');
    tela.responder('PUT', '/api/saidas/100', recusa, 400);

    expect(tela.erro('Valor (R$)')).toBe('O valor deve ser maior que zero.');
  });

  it('T42A_EditarSerie_ExplicaQueODiaNaoMuda_EUsaSoEstaComoPadrao', () => {
    const tela = abrir();
    tela.editar('"Internet" de 10/03/2027');
    expect(tela.existeCampo('Data')).toBe(false);
    expect(tela.existeCampo('Vencimento')).toBe(false);
    expect(tela.texto()).toContain('Para mudar o dia, exclua “esta e as próximas”');
    expect(tela.escolhido('O que mudar')).toBe('Só esta');
    tela.digitar('Valor (R$)', '120');
    tela.clicar('Salvar');

    const url = '/api/saidas/101?escopo=somente-esta';
    expect(tela.responder('PUT', url, { ...internet, valor: 120 })).toEqual({
      data: '2027-03-10',
      vencimento: '2027-03-10',
      categoriaId: 1,
      descricao: 'Internet',
      valor: 120,
      forma: 9,
    });
  });

  it('T42A_EditarSerie_EstaEAsProximas_EnviaOEscopo', () => {
    const tela = abrir();
    tela.editar('"Internet" de 10/03/2027');
    tela.escolher('O que mudar', 'Esta e as próximas');
    tela.clicar('Salvar');
    tela.responder('PUT', '/api/saidas/101?escopo=esta-e-proximas', internet);

    expect(tela.texto()).toContain('As próximas da série também mudaram.');
  });

  it('T42A_B12_ContaPagaParaADefinir_MostraAMensagemDaApi', () => {
    const tela = abrir([{ ...internet, forma: 1, pessoa: 1, responsavel: 1, situacao: 2 }]);
    tela.editar('"Internet" de 10/03/2027');
    tela.escolher('Forma de pagamento', 'A definir');
    tela.clicar('Salvar');
    const mensagem = 'Defina a forma de pagamento antes de marcar a conta como paga.';
    tela.responder('PUT', '/api/saidas/101?escopo=somente-esta', erro422(mensagem), 422);

    expect(tela.aviso()).toBe(mensagem);
  });

  it('T42A_Edicao_OfereceODesativadoQueASaidaJaUsa_ENaoOsOutros', () => {
    const tela = abrir([
      { ...mercado, categoriaId: 20, forma: 8, pessoa: null, cofrinhoId: 9, responsavel: 1 },
    ]);
    tela.editar('"Mercado" de 05/03/2027');

    expect(tela.escolhido('Categoria')).toBe('Antiga');
    expect(tela.opcoes('Categoria')).not.toContain('Outra antiga');
    expect(tela.escolhido('Forma de pagamento')).toBe('Parado');
  });

  it('T42A_VencimentoDaSaidaUnica_EReenviado_ParaAEdicaoNaoApagar', () => {
    const tela = abrir([{ ...mercado, vencimento: '2027-03-20' }]);
    tela.editar('"Mercado" de 05/03/2027');
    tela.clicar('Salvar');

    expect(tela.responder('PUT', '/api/saidas/100', mercado)).toEqual({
      ...CORPO_DO_MERCADO,
      vencimento: '2027-03-20',
    });
  });

  it('T42A_CancelarEdicao_FechaSemChamarAApi', () => {
    const tela = abrir();
    tela.editar('"Mercado" de 05/03/2027');
    tela.clicar('Cancelar');

    expect(tela.http.match(() => true)).toEqual([]);
    expect(tela.botao('Salvar')).toBeUndefined();
    expect(tela.botao('Editar "Mercado" de 05/03/2027')!.disabled).toBe(false);
  });

  it('T42A_ExcluirSaidaUnica_PedeConfirmacao_SemPerguntarOEscopo', () => {
    const tela = abrir();
    tela.clicar('Excluir "Mercado" de 05/03/2027');
    tela.http.expectNone('/api/saidas/100');
    expect(tela.botao('Excluir só esta')).toBeUndefined();

    tela.clicar('Excluir');
    tela.responder('DELETE', '/api/saidas/100', null, 204);
    tela.responderLista([internet]);
    expect(tela.texto()).toContain('Saída "Mercado" de 05/03/2027 excluída.');
    expect(tela.linhas()).toHaveLength(1);
  });

  it.each([
    ['Excluir só esta', 'somente-esta'],
    ['Excluir esta e as próximas', 'esta-e-proximas'],
  ])('T42A_B06_ExcluirDaSerie_%s_EnviaOEscopo', (botao, escopo) => {
    const tela = abrir();
    tela.clicar('Excluir "Internet" de 10/03/2027');
    expect(tela.texto()).toContain('Ela faz parte de uma série');
    tela.clicar(botao);

    tela.responder('DELETE', `/api/saidas/101?escopo=${escopo}`, null, 204);
    tela.responderLista([mercado]);
    expect(tela.linhas()).toHaveLength(1);
  });

  it('T42A_TrocarDeMes_FechaOFormulario_EIgnoraARespostaAtrasada', () => {
    const tela = abrir();
    tela.editar('"Mercado" de 05/03/2027');
    tela.mudar('mes', '4');
    expect(tela.botao('Salvar')).toBeUndefined();
    expect(tela.linhas()).toEqual([]);

    tela.mudar('mes', '5');
    const abril = tela.http.expectOne('/api/saidas?ano=2027&mes=4');
    expect(abril.cancelled).toBe(true);
  });
});
