import { Series } from '../../core/painel-api';

/** Completa com zeros até dezembro. */
const ano = (...valores: number[]) =>
  Array.from({ length: 12 }, (_, posicao) => valores[posicao] ?? 0);

/** Séries com os números fictícios do gabarito da T-39 (CA-12, C-23), no formato do D-44. */
export const SERIES: Series = {
  entradasESaidas: {
    entradas: ano(7500, 8150, 7250),
    saidas: ano(2470, 2970, 2640, 1450, 560, 500),
  },
  evolucaoDoSaldo: {
    disponivel: ano(7910, 12980, 17840, 16540, 15980, 15480),
    comprometido: ano(5480, 4150, 2510, 1060, 500),
    saldoLivre: ano(-2430, 8830, 15330, 15480, 15480, 15480),
  },
  despesasPorCategoria: [
    { categoriaId: 13, nome: 'Alimentação', valores: ano(200, 300) },
    { categoriaId: 1, nome: 'Casa', valores: ano(1100, 1100, 1000) },
    { categoriaId: 7, nome: 'Igreja', valores: ano() },
    { categoriaId: 9, nome: 'Lazer', valores: ano(80) },
  ],
  gastosPorResponsavel: [
    { pessoa: 1, valores: ano(790, 670, 690) },
    { pessoa: 2, valores: ano(1600, 2210, 1700) },
    { pessoa: null, valores: ano(80, 90, 250, 250) },
  ],
  evolucaoDosCofrinhos: {
    reservado: ano(500, 700, 700, 800),
    cofrinhos: [
      { cofrinhoId: 4, nome: 'Carro', valores: ano(200, 350, 350, 350) },
      { cofrinhoId: 1, nome: 'Dia a dia', valores: ano(300, 350, 350, 450) },
      { cofrinhoId: 8, nome: 'Viagem', valores: ano() },
    ],
  },
  faturasDosCartoes: [
    { cartaoId: 2, nome: 'Crédito Ari', valores: ano(190, 70, 190) },
    { cartaoId: 1, nome: 'Crédito Asafe', valores: ano(0, 360, 300, 300, 60) },
    { cartaoId: 3, nome: 'Sem compras', valores: ano() },
  ],
  transferencias: { ariParaAsafe: ano(), asafeParaAri: ano() },
};

export const SERIES_ZERADAS: Series = {
  entradasESaidas: { entradas: ano(), saidas: ano() },
  evolucaoDoSaldo: { disponivel: ano(), comprometido: ano(), saldoLivre: ano() },
  despesasPorCategoria: [],
  gastosPorResponsavel: [],
  evolucaoDosCofrinhos: { reservado: ano(), cofrinhos: [] },
  faturasDosCartoes: [],
  transferencias: { ariParaAsafe: ano(), asafeParaAri: ano() },
};
