import { abrirTela, erro400 } from '../../../testing';
import { LancarEntrada } from './lancar-entrada';

const URL = '/api/entradas';

describe('LancarEntrada', () => {
  it('T42_Entrada_LancaConfirmaEMantemDataEQuemRecebe', () => {
    const tela = abrirTela(LancarEntrada);
    expect(tela.foco()).toBe('Valor (R$)');
    tela.digitar('Valor (R$)', '3.500,00');
    tela.escolher('Tipo', 'Salário fixo');
    tela.escolher('Quem recebe', 'Ari');
    tela.digitar('Data', '05032027');
    tela.clicar('Lançar entrada');

    const corpo = { data: '2027-03-05', tipo: 1, valor: 3500, pessoa: 1, descricao: '' };
    expect(tela.responder('POST', URL, { ...corpo, descricao: null }, 201)).toEqual(corpo);
    expect(tela.texto()).toContain(
      'Entrada lançada: Salário fixo, R$ 3.500,00 na conta de Ari, em 05/03/2027.',
    );
    expect(tela.valor('Valor (R$)')).toBe('');
    expect(tela.escolhido('Tipo')).toBe('Escolha…');
    expect(tela.escolhido('Quem recebe')).toBe('Ari');
    expect(tela.valor('Data')).toBe('05/03/2027');
  });

  it('T42_Entrada_OfereceOsOitoTiposDaRF09', () => {
    expect(abrirTela(LancarEntrada).opcoes('Tipo').slice(1)).toEqual([
      'Salário fixo',
      'Comissão',
      'Vale',
      'VR',
      'VT',
      '1ª parcela do 13º',
      '2ª parcela do 13º',
      'Outros',
    ]);
  });

  it('T42_EntradaSemTipo_MostraO400NoCampo', () => {
    const tela = abrirTela(LancarEntrada);
    tela.clicar('Lançar entrada');
    tela.responder('POST', URL, erro400('tipo', 'Informe o tipo da entrada.'), 400);

    expect(tela.erro('Tipo')).toBe('Informe o tipo da entrada.');
    expect(tela.foco()).toBe('Tipo');
  });
});
