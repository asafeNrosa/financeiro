/** Datas na tela em dd/MM/aaaa e na API em aaaa-MM-dd (D-56). */
export const DATA_INVALIDA = 'Digite uma data que exista, como 05/03/2027.';

/**
 * Lê "5/3/2027" ou só os números, "05032027". Em branco vira `null`; data que não existe
 * ou sem ano de 4 dígitos vira `undefined`.
 */
export function lerData(texto: string): string | null | undefined {
  const limpo = texto.trim();
  if (limpo === '') {
    return null;
  }
  const partes =
    /^(\d{1,2})\/(\d{1,2})\/(\d{4})$/.exec(limpo) ?? /^(\d{2})(\d{2})(\d{4})$/.exec(limpo);
  if (!partes || partes[3] === '0000') {
    return undefined;
  }
  const iso = `${partes[3]}-${partes[2].padStart(2, '0')}-${partes[1].padStart(2, '0')}`;
  const data = new Date(`${iso}T00:00:00Z`);
  const existe = !Number.isNaN(data.getTime()) && data.toISOString().startsWith(iso);
  return existe ? iso : undefined;
}

export function escreverData(iso: string): string {
  return iso.split('-').reverse().join('/');
}

/** Dia de hoje em dd/MM/aaaa no fuso do casal (C-11). Sugestão de digitação (D-56) e data dos saldos atuais (D-69). */
export function hoje(): string {
  return new Intl.DateTimeFormat('pt-BR', {
    timeZone: 'America/Sao_Paulo',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).format(new Date());
}
