import { abrirTela, erro400, erro422 } from '../../../testing';
import { LancarTransferencia } from './lancar-transferencia';

const URL = '/api/transferencias';

describe('LancarTransferencia', () => {
  it.each([
    ['Ari para Asafe', 1, 2, 'de Ari para Asafe'],
    ['Asafe para Ari', 2, 1, 'de Asafe para Ari'],
  ])('T42_Transferencia_%s_EnviaOrigemEDestino', (sentido, origem, destino, frase) => {
    const tela = abrirTela(LancarTransferencia);
    tela.digitar('Valor (R$)', '300');
    tela.escolher('Sentido', sentido);
    tela.digitar('Descrição', 'Aluguel');
    tela.digitar('Data', '05/03/2027');
    tela.clicar('Lançar transferência');

    const corpo = { data: '2027-03-05', valor: 300, descricao: 'Aluguel', origem, destino };
    expect(tela.responder('POST', URL, corpo, 201)).toEqual(corpo);
    expect(tela.texto()).toContain(
      `Transferência lançada: Aluguel, R$ 300,00 ${frase}, em 05/03/2027.`,
    );
    expect(tela.valor('Data')).toBe('05/03/2027');
    expect(tela.escolhido('Sentido')).toBe('Escolha…');
  });

  it('T42_TransferenciaSemSentido_MostraO400NoCampo', () => {
    const tela = abrirTela(LancarTransferencia);
    tela.clicar('Lançar transferência');
    tela.responder('POST', URL, erro400('origem', 'Informe quem envia (origem).'), 400);

    expect(tela.erro('Sentido')).toBe('Informe quem envia (origem).');
  });

  it('T42_TransferenciaComSaldoNegativo_MostraO422NoTopo', () => {
    const tela = abrirTela(LancarTransferencia);
    tela.clicar('Lançar transferência');
    const mensagem = 'Lançamento recusado: o saldo da conta de Ari ficaria negativo.';
    tela.responder('POST', URL, erro422(mensagem), 422);

    expect(tela.aviso()).toBe(mensagem);
    expect(tela.foco()).toBe(mensagem);
  });
});
