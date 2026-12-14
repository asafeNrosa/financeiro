import { hoje } from './datas';

export interface Periodo {
  ano: number;
  mes: number;
}

export const MESES = [
  'Janeiro',
  'Fevereiro',
  'Março',
  'Abril',
  'Maio',
  'Junho',
  'Julho',
  'Agosto',
  'Setembro',
  'Outubro',
  'Novembro',
  'Dezembro',
];

/** Ano e mês do endereço; se faltar ou não existir, o mês de hoje (D-58). */
export function lerPeriodo(ano: string | undefined, mes: string | undefined): Periodo {
  const lido = { ano: lerAno(ano ?? ''), mes: /^\d{1,2}$/.test(mes ?? '') ? Number(mes) : 0 };
  if (lido.ano !== null && lido.mes >= 1 && lido.mes <= 12) {
    return { ano: lido.ano, mes: lido.mes };
  }
  const [, mesAtual, anoAtual] = hoje().split('/').map(Number);
  return { ano: anoAtual, mes: mesAtual };
}

/** Mês de uma data da API (aaaa-MM-dd). */
export function periodoDaData(iso: string): Periodo {
  const [ano, mes] = iso.split('-').map(Number);
  return { ano, mes };
}

/** Ano de 1 a 9999, os que a API aceita; senão, nulo. */
export function lerAno(texto: string): number | null {
  return /^\d{1,4}$/.test(texto.trim()) && Number(texto) > 0 ? Number(texto) : null;
}

export function mesVizinho({ ano, mes }: Periodo, distancia: 1 | -1): Periodo {
  const vizinho = mes + distancia;
  if (vizinho < 1) {
    return { ano: ano - 1, mes: 12 };
  }
  return vizinho > 12 ? { ano: ano + 1, mes: 1 } : { ano, mes: vizinho };
}

/** "março de 2027". */
export function escreverPeriodo({ ano, mes }: Periodo): string {
  return `${MESES[mes - 1].toLowerCase()} de ${ano}`;
}
