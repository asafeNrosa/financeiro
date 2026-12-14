import { abrirTela, erro400, erro422 } from '../../../testing';
import { LancarDeposito } from './lancar-deposito';

const base = { objetivo: null, saldoInicial: 0, meta: 0 };
const COFRINHOS = [
  { ...base, id: 4, nome: 'Carro', titular: 2, ativo: true },
  { ...base, id: 6, nome: 'Compartilhado 1', titular: 3, ativo: true },
  { ...base, id: 9, nome: 'Parado', titular: 1, ativo: false },
];

describe('LancarDeposito', () => {
  function abrir() {
    const tela = abrirTela(LancarDeposito);
    tela.responder('GET', '/api/cofrinhos', COFRINHOS);
    tela.digitar('Valor (R$)', '100');
    tela.digitar('Data', '05/03/2027');
    return tela;
  }

  it('T42_CA26_DepositoNoCompartilhado_PedeAContaDeOrigem', () => {
    const tela = abrir();
    expect(tela.opcoes('Cofrinho')).toEqual(['Escolha…', 'Carro', 'Compartilhado 1']);
    tela.escolher('Cofrinho', 'Compartilhado 1');
    tela.clicar('Lançar depósito');
    const url = '/api/cofrinhos/6/depositos';
    tela.responder('POST', url, erro400('contaOrigem', 'Informe a conta de origem.'), 400);
    expect(tela.erro('Sai da conta de')).toBe('Informe a conta de origem.');

    tela.escolher('Sai da conta de', 'Ari');
    tela.clicar('Lançar depósito');
    const corpo = { data: '2027-03-05', valor: 100, contaOrigem: 1 };
    expect(tela.responder('POST', url, corpo, 201)).toEqual(corpo);
    expect(tela.texto()).toContain(
      'Depósito lançado: R$ 100,00 da conta de Ari para "Compartilhado 1", em 05/03/2027.',
    );
    expect(tela.foco()).toBe('Valor (R$)');
    expect(tela.escolhido('Cofrinho')).toBe('Escolha…');
    expect(tela.valor('Data')).toBe('05/03/2027');
  });

  it('T42_DepositoNoIndividual_InformaOTitular_ENaoEnviaContaEscondida', () => {
    const tela = abrir();
    tela.escolher('Cofrinho', 'Compartilhado 1');
    tela.escolher('Sai da conta de', 'Ari');
    tela.escolher('Cofrinho', 'Carro');
    expect(tela.existeCampo('Sai da conta de')).toBe(false);
    expect(tela.texto()).toContain('O dinheiro sai da conta de Asafe');
    tela.clicar('Lançar depósito');

    const mensagem = 'Lançamento recusado: o saldo da conta de Asafe ficaria negativo.';
    expect(
      tela.responder('POST', '/api/cofrinhos/4/depositos', erro422(mensagem), 422),
    ).toMatchObject({ contaOrigem: null });
    expect(tela.aviso()).toBe(mensagem);
  });

  it('T42_DepositoSemCofrinho_PedeParaEscolher_SemChamarAApi', () => {
    const tela = abrir();
    tela.clicar('Lançar depósito');

    expect(tela.http.match(() => true)).toEqual([]);
    expect(tela.erro('Cofrinho')).toBe('Escolha o cofrinho.');
  });
});
