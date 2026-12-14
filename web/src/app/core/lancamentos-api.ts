import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Corpo } from './cadastros-api';
import { Periodo } from './periodo';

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

/** Números do enum `SituacaoConta` da API (RF-08). */
export const SITUACAO = { pendente: 1, paga: 2 } as const;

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

export function nomeDoTipo(tipo: number): string {
  return TIPOS_DE_ENTRADA.find((opcao) => opcao.valor === tipo)?.nome ?? '';
}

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

/** Saída gravada, com o responsável já calculado pela API (D-31). */
export interface Saida {
  id: number;
  data: string;
  categoriaId: number;
  descricao: string;
  valor: number;
  forma: number;
  pessoa: number | null;
  cartaoId: number | null;
  cofrinhoId: number | null;
  pessoaCofrinho: number | null;
  vencimento: string | null;
  situacao: number;
  dataPagamento: string | null;
  faturaReferencia: string | null;
  faturaVencimento: string | null;
  serieId: number | null;
  numeroParcela: number | null;
  responsavel: number | null;
}

/** Resposta da saída recorrente ou parcelada, com as saídas geradas em ordem de data (D-33). */
export interface Serie {
  descricao: string;
  valor: number;
  saidas: Saida[];
}

export interface Entrada {
  id: number;
  data: string;
  tipo: number;
  valor: number;
  pessoa: number;
  descricao: string | null;
}

export interface Deposito {
  id: number;
  data: string;
  valor: number;
  cofrinhoId: number;
  contaOrigem: number;
}

export interface Transferencia {
  id: number;
  data: string;
  valor: number;
  descricao: string;
  origem: number;
  destino: number;
}

export type EntradaRequest = Corpo<Omit<Entrada, 'id'>>;
/** O cofrinho vai no endereço, ao criar, e não muda na edição (D-38, D-39). */
export type DepositoRequest = Corpo<Omit<Deposito, 'id' | 'cofrinhoId'>>;
export type TransferenciaRequest = Corpo<Omit<Transferencia, 'id'>>;

/** Alcance da edição e da exclusão de uma saída de série (B-06, D-35). */
export type Escopo = 'somente-esta' | 'esta-e-proximas';

/** Endpoints de lançamentos (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class LancamentosApi {
  private readonly http = inject(HttpClient);

  lancarSaida(corpo: SaidaRequest): Observable<Saida | Serie> {
    return this.http.post<Saida | Serie>('/api/saidas', corpo);
  }

  lancarEntrada(corpo: EntradaRequest): Observable<Entrada> {
    return this.http.post<Entrada>('/api/entradas', corpo);
  }

  depositar(cofrinhoId: number, corpo: DepositoRequest): Observable<Deposito> {
    return this.http.post<Deposito>(`/api/cofrinhos/${cofrinhoId}/depositos`, corpo);
  }

  transferir(corpo: TransferenciaRequest): Observable<Transferencia> {
    return this.http.post<Transferencia>('/api/transferencias', corpo);
  }

  listarSaidas({ ano, mes }: Periodo): Observable<Saida[]> {
    return this.http.get<Saida[]>('/api/saidas', { params: { ano, mes } });
  }

  /** Sem escopo, a API altera só esta saída (D-35). */
  editarSaida(id: number, corpo: SaidaRequest, escopo?: Escopo): Observable<Saida> {
    return this.http.put<Saida>(`/api/saidas/${id}`, corpo, {
      params: { ...(escopo && { escopo }) },
    });
  }

  excluirSaida(id: number, escopo?: Escopo): Observable<void> {
    return this.http.delete<void>(`/api/saidas/${id}`, { params: { ...(escopo && { escopo }) } });
  }

  /** Só conta fixa, e não "A definir": quem recusa é a API (B-12, D-36). */
  pagarSaida(id: number, dataPagamento: string | null): Observable<Saida> {
    return this.http.post<Saida>(`/api/saidas/${id}/pagar`, { dataPagamento });
  }

  listarEntradas({ ano, mes }: Periodo): Observable<Entrada[]> {
    return this.http.get<Entrada[]>('/api/entradas', { params: { ano, mes } });
  }

  editarEntrada(id: number, corpo: EntradaRequest): Observable<Entrada> {
    return this.http.put<Entrada>(`/api/entradas/${id}`, corpo);
  }

  excluirEntrada(id: number): Observable<void> {
    return this.http.delete<void>(`/api/entradas/${id}`);
  }

  listarDepositos({ ano, mes }: Periodo): Observable<Deposito[]> {
    return this.http.get<Deposito[]>('/api/depositos', { params: { ano, mes } });
  }

  editarDeposito(id: number, corpo: DepositoRequest): Observable<Deposito> {
    return this.http.put<Deposito>(`/api/depositos/${id}`, corpo);
  }

  excluirDeposito(id: number): Observable<void> {
    return this.http.delete<void>(`/api/depositos/${id}`);
  }

  listarTransferencias({ ano, mes }: Periodo): Observable<Transferencia[]> {
    return this.http.get<Transferencia[]>('/api/transferencias', { params: { ano, mes } });
  }

  editarTransferencia(id: number, corpo: TransferenciaRequest): Observable<Transferencia> {
    return this.http.put<Transferencia>(`/api/transferencias/${id}`, corpo);
  }

  excluirTransferencia(id: number): Observable<void> {
    return this.http.delete<void>(`/api/transferencias/${id}`);
  }
}
