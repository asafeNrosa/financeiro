import { escreverData, hoje, lerData } from './datas';

describe('datas', () => {
  afterEach(() => vi.useRealTimers());

  it.each([
    ['05/03/2027', '2027-03-05'],
    ['5/3/2027', '2027-03-05'],
    ['05032027', '2027-03-05'],
    ['29/02/2028', '2028-02-29'],
    [' ', null],
    ['29/02/2027', undefined],
    ['31/04/2027', undefined],
    ['05/13/2027', undefined],
    ['05/03/27', undefined],
    ['05/03', undefined],
    ['01/01/0000', undefined],
    ['amanhã', undefined],
  ])('T42_LerData_%s', (texto, esperado) => {
    expect(lerData(texto)).toBe(esperado);
  });

  it('T42_EscreverData_EmDiaMesAno', () => {
    expect(escreverData('2027-03-05')).toBe('05/03/2027');
  });

  it('T42_Hoje_EODiaEmSaoPaulo_ENaoEmUtc', () => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2027-03-06T01:30:00Z') });

    expect(hoje()).toBe('05/03/2027');
  });
});
