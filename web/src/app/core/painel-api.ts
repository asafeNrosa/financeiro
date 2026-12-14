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

/** 12 valores, de janeiro a dezembro (D-44). */
export type Valores = readonly number[];

/** As séries dos 7 gráficos, todas calculadas pela API (RF-17, D-44). */
export interface Series {
  entradasESaidas: { entradas: Valores; saidas: Valores };
  evolucaoDoSaldo: { disponivel: Valores; comprometido: Valores; saldoLivre: Valores };
  despesasPorCategoria: { categoriaId: number; nome: string; valores: Valores }[];
  /** Pessoa nula: saídas sem responsável (RN-01). */
  gastosPorResponsavel: { pessoa: number | null; valores: Valores }[];
  evolucaoDosCofrinhos: {
    reservado: Valores;
    cofrinhos: { cofrinhoId: number; nome: string; valores: Valores }[];
  };
  faturasDosCartoes: { cartaoId: number; nome: string; valores: Valores }[];
  transferencias: { ariParaAsafe: Valores; asafeParaAri: Valores };
}

/** Filtros das séries, que cobrem sempre o ano inteiro (D-44). */
export type FiltrosDasSeries = Omit<Filtros, 'mes' | 'posicao'>;

/** Um item do detalhamento, com o valor e o percentual calculados pela API (RN-15, D-45). */
export interface ItemDoDetalhamento {
  descricao: string;
  /** Nulas em "Demais itens". */
  categoriaId: number | null;
  categoria: string | null;
  valor: number;
  /** Fração do Total de saídas com os mesmos filtros: 0,25 é 25%. */
  percentual: number;
  /** Quantos itens "Demais itens" soma; nulo nos outros. */
  itensAgrupados: number | null;
}

/** Filtros do detalhamento, que não depende da posição dos saldos (D-45). */
export type FiltrosDoDetalhamento = Omit<Filtros, 'posicao'>;

/** Só os filtros escolhidos, para a consulta e para o endereço da tela. */
export function parametros(
  filtros: Filtros | FiltrosDasSeries | FiltrosDoDetalhamento,
): Record<string, string | number> {
  return Object.fromEntries(Object.entries(filtros).filter(([, valor]) => valor !== null));
}

/** Endpoints do painel (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class PainelApi {
  private readonly http = inject(HttpClient);

  obterIndicadores(filtros: Filtros): Observable<Indicadores> {
    return this.http.get<Indicadores>('/api/painel', { params: parametros(filtros) });
  }

  obterSeries(filtros: FiltrosDasSeries): Observable<Series> {
    return this.http.get<Series>('/api/painel/series', { params: parametros(filtros) });
  }

  obterDetalhamento(filtros: FiltrosDoDetalhamento): Observable<ItemDoDetalhamento[]> {
    return this.http.get<ItemDoDetalhamento[]>('/api/painel/detalhamento', {
      params: parametros(filtros),
    });
  }
}
