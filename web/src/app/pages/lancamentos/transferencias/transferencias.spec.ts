import { abrirTela } from '../../../testing';
import { Transferencias } from './transferencias';

const LISTA = '/api/transferencias?ano=2027&mes=3';
const aluguel = {
  id: 40,
  data: '2027-03-08',
  valor: 300,
  descricao: 'Aluguel',
  origem: 2,
  destino: 1,
};

describe('Transferencias', () => {
  function abrir() {
    const tela = abrirTela(Transferencias, { ano: '2027', mes: '3' });
    tela.responder('GET', LISTA, [aluguel]);
    return tela;
  }

  it('T42A_EditarTransferencia_VemPreenchida_EMudaOSentido', () => {
    const tela = abrir();
    expect(tela.linhas()).toEqual([
      '08/03/2027 | Aluguel | Asafe | Ari | R$ 300,00 | Editar Excluir',
    ]);
    tela.clicar('Editar "Aluguel" de 08/03/2027');
    expect(tela.escolhido('Sentido')).toBe('Asafe para Ari');
    tela.escolher('Sentido', 'Ari para Asafe');
    tela.clicar('Salvar');

    const editada = { ...aluguel, origem: 1, destino: 2 };
    expect(tela.responder('PUT', '/api/transferencias/40', editada)).toEqual({
      data: '2027-03-08',
      valor: 300,
      descricao: 'Aluguel',
      origem: 1,
      destino: 2,
    });
    expect(tela.texto()).toContain('Transferência salva: Aluguel, R$ 300,00 de Ari para Asafe');
  });

  it('T42A_ExcluirTransferencia_PedeConfirmacao', () => {
    const tela = abrir();
    tela.clicar('Excluir "Aluguel" de 08/03/2027');
    tela.clicar('Excluir');
    tela.responder('DELETE', '/api/transferencias/40', null, 204);

    expect(tela.texto()).toContain('Transferência "Aluguel" de 08/03/2027 excluída.');
  });
});
