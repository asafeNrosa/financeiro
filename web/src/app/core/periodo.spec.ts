import { escreverPeriodo, lerPeriodo, mesVizinho } from './periodo';

describe('periodo', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'], now: new Date('2028-01-01T01:00:00Z') });
  });
  afterEach(() => vi.useRealTimers());

  it('T42A_LerPeriodo_DoEndereco', () => {
    expect(lerPeriodo('2030', '3')).toEqual({ ano: 2030, mes: 3 });
  });

  it.each([
    [undefined, undefined],
    ['2030', undefined],
    ['2030', '13'],
    ['2030', '0'],
    ['0', '5'],
    ['abc', '5'],
  ])('T42A_LerPeriodo_Invalido_%s_%s_AbreOMesDeHojeEmSaoPaulo', (ano, mes) => {
    expect(lerPeriodo(ano, mes)).toEqual({ ano: 2027, mes: 12 });
  });

  it('T42A_MesVizinho_AtravessaOAno', () => {
    expect(mesVizinho({ ano: 2027, mes: 12 }, 1)).toEqual({ ano: 2028, mes: 1 });
    expect(mesVizinho({ ano: 2028, mes: 1 }, -1)).toEqual({ ano: 2027, mes: 12 });
    expect(mesVizinho({ ano: 2028, mes: 5 }, 1)).toEqual({ ano: 2028, mes: 6 });
  });

  it('T42A_EscreverPeriodo_PorExtenso', () => {
    expect(escreverPeriodo({ ano: 2027, mes: 3 })).toBe('março de 2027');
  });
});
