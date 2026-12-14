import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Corpo } from './cadastros-api';

/** Números do enum `FormaPagamento` da API. */
export const FORMA = {
  pix: 1,
  debito: 2,
  credito: 3,
  vr: 4,
  vt: 5,
  dinheiro: 6,
  boleto: 7,
  cofrinho: 8,
  aDefinir: 9,
} as const;

/** Tipos de entrada da RF-09, com os números do enum `TipoEntrada` da API. */
export const TIPOS_DE_ENTRADA = [
  { valor: 1, nome: 'Salário fixo' },
  { valor: 2, nome: 'Comissão' },
  { valor: 3, nome: 'Vale' },
  { valor: 4, nome: 'VR' },
  { valor: 5, nome: 'VT' },
  { valor: 6, nome: '1ª parcela do 13º' },
  { valor: 7, nome: '2ª parcela do 13º' },
  { valor: 8, nome: 'Outros' },
];

/** Datas em aaaa-MM-dd. Só vão os campos que valem para a forma e a repetição (D-31, D-33). */
export interface SaidaRequest extends Corpo<{
  data: string;
  categoriaId: number;
  descricao: string;
  valor: number;
  forma: number;
}> {
  pessoa?: number | null;
  cartaoId?: number | null;
  cofrinhoId?: number | null;
  pessoaCofrinho?: number | null;
  vencimento?: string | null;
  recorrencia?: { tipo: 'mensal'; fim: string | null };
  parcelas?: number | null;
}

export interface Saida {
  data: string;
  descricao: string;
  valor: number;
  faturaVencimento: string | null;
}

/** Resposta da saída recorrente ou parcelada, com as saídas geradas em ordem de data (D-33). */
export interface Serie {
  descricao: string;
  valor: number;
  saidas: Saida[];
}

export interface Entrada {
  data: string;
  tipo: number;
  valor: number;
  pessoa: number;
  descricao: string | null;
}

export interface Deposito {
  data: string;
  valor: number;
  contaOrigem: number;
}

export interface Transferencia {
  data: string;
  valor: number;
  descricao: string;
  origem: number;
  destino: number;
}

/** Endpoints que criam lançamentos (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class LancamentosApi {
  private readonly http = inject(HttpClient);

  lancarSaida(corpo: SaidaRequest): Observable<Saida | Serie> {
    return this.http.post<Saida | Serie>('/api/saidas', corpo);
  }

  lancarEntrada(corpo: Corpo<Entrada>): Observable<Entrada> {
    return this.http.post<Entrada>('/api/entradas', corpo);
  }

  depositar(cofrinhoId: number, corpo: Corpo<Deposito>): Observable<Deposito> {
    return this.http.post<Deposito>(`/api/cofrinhos/${cofrinhoId}/depositos`, corpo);
  }

  transferir(corpo: Corpo<Transferencia>): Observable<Transferencia> {
    return this.http.post<Transferencia>('/api/transferencias', corpo);
  }
}
