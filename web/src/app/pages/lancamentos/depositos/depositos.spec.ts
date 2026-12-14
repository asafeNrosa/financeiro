import { abrirTela, erro422 } from '../../../testing';
import { Depositos } from './depositos';

const LISTA = '/api/depositos?ano=2027&mes=3';
const base = { objetivo: null, saldoInicial: 0, meta: 0 };
const COFRINHOS = [
  { ...base, id: 4, nome: 'Carro', titular: 2, ativo: false },
  { ...base, id: 6, nome: 'Juntos', titular: 3, ativo: true },
];
const noJuntos = { id: 30, data: '2027-03-05', valor: 100, cofrinhoId: 6, contaOrigem: 1 };
const noCarro = { id: 31, data: '2027-03-06', valor: 50, cofrinhoId: 4, contaOrigem: 2 };

describe('Depositos', () => {
  function abrir() {
    const tela = abrirTela(Depositos, { ano: '2027', mes: '3' });
    tela.responder('GET', LISTA, [noJuntos, noCarro]);
    tela.responder('GET', '/api/cofrinhos', COFRINHOS);
    return tela;
  }

  it('T42A_EditarDeposito_MudaValorEConta_MasNaoOCofrinho', () => {
    const tela = abrir();
    expect(tela.linhas()[0]).toBe('05/03/2027 | Juntos | Ari | R$ 100,00 | Editar Excluir');
    tela.clicar('Editar depósito em "Juntos" de 05/03/2027');
    tela.responder('GET', '/api/cofrinhos', COFRINHOS);
    expect(tela.existeCampo('Cofrinho')).toBe(false);
    expect(tela.texto()).toContain('Cofrinho: Juntos. Ele não muda na edição');
    expect(tela.escolhido('Sai da conta de')).toBe('Ari');

    tela.digitar('Valor (R$)', '150');
    tela.escolher('Sai da conta de', 'Asafe');
    tela.clicar('Salvar');
    const editado = { ...noJuntos, valor: 150, contaOrigem: 2 };
    expect(tela.responder('PUT', '/api/depositos/30', editado)).toEqual({
      data: '2027-03-05',
      valor: 150,
      contaOrigem: 2,
    });
    expect(tela.texto()).toContain('Depósito salvo: R$ 150,00 da conta de Asafe para "Juntos"');
  });

  it('T42A_EditarDeposito_EmCofrinhoDesativado_EPossivel_EMostraO422', () => {
    const tela = abrir();
    tela.clicar('Editar depósito em "Carro" de 06/03/2027');
    tela.responder('GET', '/api/cofrinhos', COFRINHOS);
    tela.digitar('Valor (R$)', '9999');
    tela.clicar('Salvar');
    const mensagem = 'Lançamento recusado: o saldo da conta de Asafe ficaria negativo.';
    tela.responder('PUT', '/api/depositos/31', erro422(mensagem), 422);

    expect(tela.aviso()).toBe(mensagem);
  });

  it('T42A_ExcluirDeposito_PedeConfirmacao', () => {
    const tela = abrir();
    tela.clicar('Excluir depósito em "Juntos" de 05/03/2027');
    tela.clicar('Excluir');
    tela.responder('DELETE', '/api/depositos/30', null, 204);

    expect(tela.texto()).toContain('Excluído: depósito em "Juntos" de 05/03/2027.');
  });
});
