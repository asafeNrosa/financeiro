import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Filtros do painel, com os nomes dos parâmetros da API. Nulo é "todos" (RF-16, D-42, D-43). */
export interface Filtros {
  ano: number;
  /** Período dos totais; nulo é o ano inteiro. */
  mes: number | null;
  /** Data dos saldos: `inicio` ou o mês, de "1" a "12"; nula é o fim do período. */
  posicao: string | null;
  pessoa: number | null;
  categoriaId: number | null;
  forma: number | null;
  cartaoId: number | null;
}

/** Os 7 indicadores, todos calculados pela API (RF-15, D-04). */
export interface Indicadores {
  disponivel: number;
  reservado: number;
  comprometido: number;
  patrimonio: number;
  saldoLivre: number;
  entradas: number;
  saidas: number;
}

/** Só os filtros escolhidos, para a consulta e para o endereço da tela. */
export function parametros(filtros: Filtros): Record<string, string | number> {
  return Object.fromEntries(Object.entries(filtros).filter(([, valor]) => valor !== null));
}

/** Endpoints do painel (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class PainelApi {
  private readonly http = inject(HttpClient);

  obterIndicadores(filtros: Filtros): Observable<Indicadores> {
    return this.http.get<Indicadores>('/api/painel', { params: parametros(filtros) });
  }
}
