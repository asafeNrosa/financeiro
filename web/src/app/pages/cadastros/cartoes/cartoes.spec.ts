import { abrirTela, erro400, erro422 } from '../../../testing';
import { Cartoes } from './cartoes';

const URL = '/api/cartoes';
const cartao = {
  id: 7,
  nome: 'Nubank',
  pessoa: 1,
  diaFechamento: 10,
  diaVencimento: 17,
  ativo: true,
};

describe('Cartoes', () => {
  function abrir(cartoes: object[] = []) {
    const tela = abrirTela(Cartoes);
    tela.responder('GET', URL, cartoes);
    return tela;
  }

  it('T41_CriarCartao_ComFechamentoEVencimento_EnviaOsDiasEMostraNaLista', () => {
    const tela = abrir();
    tela.clicar('Novo cartão');
    tela.digitar('Nome', 'Nubank');
    tela.escolher('De quem é', 'Ari');
    tela.digitar('Dia de fechamento', '10');
    tela.digitar('Dia de vencimento', '17');
    tela.clicar('Salvar');

    expect(tela.responder('POST', URL, cartao, 201)).toEqual({
      nome: 'Nubank',
      pessoa: 1,
      diaFechamento: 10,
      diaVencimento: 17,
    });
    tela.responder('GET', URL, [cartao]);
    expect(tela.texto()).toContain('Cartão "Nubank" salvo.');
    expect(tela.linha('Nubank')).toBe('Nubank Ari Dia 10 Dia 17 Editar');
  });

  it('T41_EditarCartao_TrazOsDadosEAvisaQueOsDiasValemSoParaComprasFuturas', () => {
    const tela = abrir([cartao]);
    tela.clicar('Editar Nubank de Ari');
    expect(tela.valor('Nome')).toBe('Nubank');
    expect(tela.valor('Dia de fechamento')).toBe('10');
    expect(tela.texto()).toContain('vale só para as compras lançadas daqui para a frente');

    tela.digitar('Dia de fechamento', '25');
    tela.digitar('Dia de vencimento', '5');
    tela.clicar('Salvar');

    const editado = { ...cartao, diaFechamento: 25, diaVencimento: 5 };
    expect(tela.responder('PUT', `${URL}/7`, editado)).toEqual({
      nome: 'Nubank',
      pessoa: 1,
      diaFechamento: 25,
      diaVencimento: 5,
    });
    tela.responder('GET', URL, [editado]);
    expect(tela.linha('Nubank')).toContain('Dia 25 Dia 5');
  });

  it('T41_CartaoSemDias_EnviaNulosEApareceSemDias', () => {
    const tela = abrir();
    tela.clicar('Novo cartão');
    tela.digitar('Nome', 'Nubank');
    tela.escolher('De quem é', 'Ari');
    tela.clicar('Salvar');

    const semDias = { ...cartao, diaFechamento: null, diaVencimento: null };
    expect(tela.responder('POST', URL, semDias, 201)).toMatchObject({
      diaFechamento: null,
      diaVencimento: null,
    });
    tela.responder('GET', URL, [semDias]);
    expect(tela.linha('Nubank')).toContain('Sem dias cadastrados');
  });

  it.each([0, 32])('T41_Dia%i_VaiParaAApiEMostraO400NoCampo', (dia) => {
    const tela = abrir();
    tela.clicar('Novo cartão');
    tela.digitar('Nome', 'Nubank');
    tela.digitar('Dia de fechamento', `${dia}`);
    tela.digitar('Dia de vencimento', '17');
    tela.clicar('Salvar');

    const recusa = erro400('diaFechamento', 'O dia deve estar entre 1 e 31.');
    expect(tela.responder('POST', URL, recusa, 400)).toMatchObject({ diaFechamento: dia });
    expect(tela.erro('Dia de fechamento')).toBe('O dia deve estar entre 1 e 31.');
    expect(tela.valor('Nome')).toBe('Nubank');
  });

  it('T41_DiaQueNaoENumero_NaoEnviaComoSeEstivesseEmBranco', () => {
    const tela = abrir();
    tela.clicar('Novo cartão');
    tela.digitar('Dia de fechamento', 'dez');
    tela.clicar('Salvar');

    tela.http.expectNone(URL);
    expect(tela.erro('Dia de fechamento')).toBe('Digite um número inteiro.');
  });

  it('T41_NomeRepetido_MostraAMensagem422DaApi', () => {
    const tela = abrir();
    tela.clicar('Novo cartão');
    tela.clicar('Salvar');
    tela.responder('POST', URL, erro422('Essa pessoa já tem um cartão com esse nome.'), 422);

    expect(tela.aviso()).toBe('Essa pessoa já tem um cartão com esse nome.');
  });

  it('T41_ListaNaoCarrega_AvisaEDeixaTentarDeNovo', () => {
    const tela = abrirTela(Cartoes);
    tela.responder('GET', URL, null, 502);
    expect(tela.aviso()).toContain('O servidor não respondeu');

    tela.clicar('Tentar de novo');
    tela.responder('GET', URL, [cartao]);
    expect(tela.linha('Nubank')).toContain('Ari');
    expect(tela.aviso()).toBe('');
  });
});
