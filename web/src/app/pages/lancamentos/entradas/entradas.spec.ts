import { abrirTela } from '../../../testing';
import { Entradas } from './entradas';

const LISTA = '/api/entradas?ano=2027&mes=3';
const salario = {
  id: 10,
  data: '2027-03-05',
  tipo: 1,
  valor: 3500,
  pessoa: 1,
  descricao: null as string | null,
};

describe('Entradas', () => {
  function abrir(entradas: object[]) {
    const tela = abrirTela(Entradas, { ano: '2027', mes: '3' });
    tela.responder('GET', LISTA, entradas);
    return tela;
  }

  it('T42A_EditarEntrada_VemPreenchida_EEnviaOPut', () => {
    const tela = abrir([salario]);
    expect(tela.linhas()).toEqual([
      '05/03/2027 | Salário fixo | — | Ari | R$ 3.500,00 | Editar Excluir',
    ]);
    tela.clicar('Editar "Salário fixo" de 05/03/2027');
    expect(tela.escolhido('Tipo')).toBe('Salário fixo');
    expect(tela.escolhido('Quem recebe')).toBe('Ari');
    tela.digitar('Valor (R$)', '3.600,00');
    tela.digitar('Data', '05/04/2027');
    tela.clicar('Salvar');

    const editada = { ...salario, valor: 3600, data: '2027-04-05' };
    expect(tela.responder('PUT', '/api/entradas/10', editada)).toEqual({
      data: '2027-04-05',
      tipo: 1,
      valor: 3600,
      pessoa: 1,
      descricao: '',
    });
    tela.responder('GET', LISTA, []);
    expect(tela.texto()).toContain(
      'Entrada salva: Salário fixo, R$ 3.600,00 na conta de Ari, em 05/04/2027.',
    );
  });

  it('T42A_ExcluirEntrada_PedeConfirmacao', () => {
    const tela = abrir([{ ...salario, descricao: 'Março' }]);
    tela.clicar('Excluir "Março" de 05/03/2027');
    tela.clicar('Excluir');
    tela.responder('DELETE', '/api/entradas/10', null, 204);
    tela.responder('GET', LISTA, []);

    expect(tela.texto()).toContain('Entrada "Março" de 05/03/2027 excluída.');
  });
});
