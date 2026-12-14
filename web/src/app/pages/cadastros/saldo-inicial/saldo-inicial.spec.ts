import { abrirTela, erro400, erro404, erro422 } from '../../../testing';
import { SaldoInicial } from './saldo-inicial';

const URL = '/api/configuracao';
const ANO = 'Ano inicial';
const ARI = 'Saldo inicial da conta da Ari (R$)';
const ASAFE = 'Saldo inicial da conta do Asafe (R$)';
const configuracao = { anoInicial: 2030, saldoInicialContaAri: 1500.5, saldoInicialContaAsafe: 0 };

describe('SaldoInicial', () => {
  it('T41_AindaNaoInformado_AbreVazioESalva', () => {
    const tela = abrirTela(SaldoInicial);
    tela.responder('GET', URL, erro404('A configuração ainda não foi informada.'), 404);
    expect(tela.texto()).toContain('O saldo inicial ainda não foi informado.');
    expect(tela.valor(ANO)).toBe('');

    tela.digitar(ANO, '2030');
    tela.digitar(ARI, '1.500,50');
    tela.digitar(ASAFE, '0');
    tela.clicar('Salvar');

    expect(tela.responder('PUT', URL, configuracao)).toEqual(configuracao);
    expect(tela.texto()).toContain('Saldo inicial salvo.');
    expect(tela.valor(ARI)).toBe('1.500,50');
  });

  it('T41_AnoDiferenteDoInicial_MostraO422DaApi', () => {
    const tela = abrirTela(SaldoInicial);
    tela.responder('GET', URL, configuracao);
    expect(tela.valor(ANO)).toBe('2030');
    tela.digitar(ANO, '2031');
    tela.clicar('Salvar');

    const mensagem = 'O saldo inicial só pode ser informado para o ano inicial (2030).';
    expect(tela.responder('PUT', URL, erro422(mensagem), 422)).toMatchObject({ anoInicial: 2031 });
    expect(tela.aviso()).toBe(mensagem);
    expect(tela.texto()).not.toContain('Saldo inicial salvo.');
  });

  it('T41_SaldoNegativo_MostraO400DaApiNoCampo', () => {
    const tela = abrirTela(SaldoInicial);
    tela.responder('GET', URL, configuracao);
    tela.digitar(ASAFE, '-10,00');
    tela.clicar('Salvar');

    const recusa = erro400('saldoInicialContaAsafe', 'O valor não pode ser negativo.');
    tela.responder('PUT', URL, recusa, 400);
    expect(tela.erro(ASAFE)).toBe('O valor não pode ser negativo.');
  });

  it('T41_ValorQueNaoEDinheiro_NaoEEnviado', () => {
    const tela = abrirTela(SaldoInicial);
    tela.responder('GET', URL, configuracao);
    tela.digitar(ARI, '12.5');
    tela.clicar('Salvar');

    tela.http.expectNone(URL);
    expect(tela.erro(ARI)).toBe('Digite um valor em reais, como 1.234,56.');
  });

  it('T41_ApiForaDoAr_NaoAbreOFormularioComoSeNaoHouvesseSaldo', () => {
    const tela = abrirTela(SaldoInicial);
    tela.responder('GET', URL, null, 502);

    expect(tela.aviso()).toContain('O servidor não respondeu');
    expect(tela.existeCampo(ANO)).toBe(false);
  });
});
