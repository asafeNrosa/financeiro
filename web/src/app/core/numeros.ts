/**
 * Conversão do que a pessoa digita (D-55). Em branco vira `null`; o que não dá para
 * converter vira `undefined`. Faixa, sinal e casas decimais são regras da API.
 */
export type Digitado = number | null | undefined;

export const INTEIRO_INVALIDO = 'Digite um número inteiro.';
export const DINHEIRO_INVALIDO = 'Digite um valor em reais, como 1.234,56.';

const formatoDeDinheiro = new Intl.NumberFormat('pt-BR', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export function lerInteiro(texto: string): Digitado {
  const limpo = texto.trim();
  if (limpo === '') {
    return null;
  }
  return /^-?\d{1,9}$/.test(limpo) ? Number(limpo) : undefined;
}

/** Formato brasileiro: vírgula decimal e ponto só de milhar; "12.5" é recusado, e não adivinhado. */
export function lerDinheiro(texto: string): Digitado {
  const limpo = texto.replace('R$', '').trim();
  if (limpo === '') {
    return null;
  }
  const partes = /^(-?(?:\d{1,12}|\d{1,3}(?:\.\d{3}){1,3}))(?:,(\d{1,4}))?$/.exec(limpo);
  return partes ? Number(`${partes[1].replaceAll('.', '')}.${partes[2] ?? '0'}`) : undefined;
}

/** Valor da API no formato em que a pessoa digita. */
export function escreverDinheiro(valor: number): string {
  return formatoDeDinheiro.format(valor);
}

const formatoDeReais = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

/** Valor da API para mostrar em uma frase, como R$ 1.234,56. */
export function escreverReais(valor: number): string {
  return formatoDeReais.format(valor);
}

const formatoDePercentual = new Intl.NumberFormat('pt-BR', {
  style: 'percent',
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

/** Fração da API (0,25) como 25,00%. */
export function escreverPercentual(fracao: number): string {
  return formatoDePercentual.format(fracao);
}
