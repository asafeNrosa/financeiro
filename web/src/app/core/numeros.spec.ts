import { escreverDinheiro, lerDinheiro, lerInteiro } from './numeros';

describe('numeros', () => {
  it.each([
    ['1.234,56', 1234.56],
    ['1234,5', 1234.5],
    ['1.234', 1234],
    ['R$ 10,00', 10],
    ['0', 0],
    ['-5,00', -5],
    ['10,005', 10.005],
    ['  ', null],
    ['12.5', undefined],
    ['1,234.56', undefined],
    ['abc', undefined],
    ['10,', undefined],
  ])('T41_LerDinheiro_%s', (texto, esperado) => {
    expect(lerDinheiro(texto)).toBe(esperado);
  });

  it.each([
    ['10', 10],
    ['0', 0],
    ['32', 32],
    ['-1', -1],
    ['', null],
    ['1,5', undefined],
    ['dez', undefined],
  ])('T41_LerInteiro_%s', (texto, esperado) => {
    expect(lerInteiro(texto)).toBe(esperado);
  });

  it('T41_EscreverDinheiro_VoltaAoMesmoValorQuandoLido', () => {
    expect(escreverDinheiro(1234.5)).toBe('1.234,50');
    expect(lerDinheiro(escreverDinheiro(1234567.89))).toBe(1234567.89);
  });
});
