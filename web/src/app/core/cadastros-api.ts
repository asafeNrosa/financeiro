import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Números dos enums da API (`Pessoa` e `TitularCofrinho`). */
export const PESSOAS = [
  { valor: 1, nome: 'Ari' },
  { valor: 2, nome: 'Asafe' },
];
export const COMPARTILHADO = 3;
export const TITULARES = [...PESSOAS, { valor: COMPARTILHADO, nome: 'Compartilhado' }];

export interface Categoria {
  id: number;
  nome: string;
  ativa: boolean;
}

export interface Cofrinho {
  id: number;
  nome: string;
  titular: number;
  objetivo: string | null;
  saldoInicial: number;
  meta: number;
  ativo: boolean;
}

/** `percentualMeta` é uma fração: 1 é 100% (RN-07). */
export interface SaldoDoCofrinho {
  cofrinhoId: number;
  data: string;
  saldo: number;
  percentualMeta: number;
}

export interface Cartao {
  id: number;
  nome: string;
  pessoa: number;
  diaFechamento: number | null;
  diaVencimento: number | null;
  ativo: boolean;
}

export interface Configuracao {
  anoInicial: number;
  saldoInicialContaAri: number;
  saldoInicialContaAsafe: number;
}

export function nomeDaPessoa(pessoa: number): string {
  return PESSOAS.find((opcao) => opcao.valor === pessoa)?.nome ?? '';
}

/** Corpo enviado à API: campo em branco vai nulo, e quem recusa é a API (D-55). */
export type Corpo<T> = { [K in keyof T]: T[K] | null };
export type CartaoRequest = Corpo<Omit<Cartao, 'id' | 'ativo'>>;
export type EditarCofrinhoRequest = Corpo<Omit<Cofrinho, 'id' | 'ativo' | 'saldoInicial'>>;
export type CriarCofrinhoRequest = Corpo<Omit<Cofrinho, 'id' | 'ativo'>>;
export type ConfiguracaoRequest = Corpo<Configuracao>;

/** Endpoints de cadastros (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class CadastrosApi {
  private readonly http = inject(HttpClient);

  listarCategorias(): Observable<Categoria[]> {
    return this.http.get<Categoria[]>('/api/categorias');
  }

  /** B-05: as que podem ser usadas em lançamentos novos. */
  listarCategoriasAtivas(): Observable<Categoria[]> {
    return this.http.get<Categoria[]>('/api/categorias?ativas=true');
  }

  criarCategoria(nome: string): Observable<Categoria> {
    return this.http.post<Categoria>('/api/categorias', { nome });
  }

  renomearCategoria(id: number, nome: string): Observable<Categoria> {
    return this.http.put<Categoria>(`/api/categorias/${id}`, { nome });
  }

  desativarCategoria(id: number): Observable<void> {
    return this.http.post<void>(`/api/categorias/${id}/desativar`, null);
  }

  reativarCategoria(id: number): Observable<void> {
    return this.http.post<void>(`/api/categorias/${id}/reativar`, null);
  }

  listarCofrinhos(): Observable<Cofrinho[]> {
    return this.http.get<Cofrinho[]>('/api/cofrinhos');
  }

  criarCofrinho(corpo: CriarCofrinhoRequest): Observable<Cofrinho> {
    return this.http.post<Cofrinho>('/api/cofrinhos', corpo);
  }

  editarCofrinho(id: number, corpo: EditarCofrinhoRequest): Observable<Cofrinho> {
    return this.http.put<Cofrinho>(`/api/cofrinhos/${id}`, corpo);
  }

  desativarCofrinho(id: number): Observable<void> {
    return this.http.post<void>(`/api/cofrinhos/${id}/desativar`, null);
  }

  reativarCofrinho(id: number): Observable<void> {
    return this.http.post<void>(`/api/cofrinhos/${id}/reativar`, null);
  }

  excluirCofrinho(id: number): Observable<void> {
    return this.http.delete<void>(`/api/cofrinhos/${id}`);
  }

  /** RN-06 e RN-07: saldo até a data (aaaa-MM-dd), que a API exige (D-27). */
  obterSaldoDoCofrinho(id: number, data: string): Observable<SaldoDoCofrinho> {
    return this.http.get<SaldoDoCofrinho>(`/api/cofrinhos/${id}/saldo`, { params: { data } });
  }

  listarCartoes(): Observable<Cartao[]> {
    return this.http.get<Cartao[]>('/api/cartoes');
  }

  criarCartao(corpo: CartaoRequest): Observable<Cartao> {
    return this.http.post<Cartao>('/api/cartoes', corpo);
  }

  editarCartao(id: number, corpo: CartaoRequest): Observable<Cartao> {
    return this.http.put<Cartao>(`/api/cartoes/${id}`, corpo);
  }

  obterConfiguracao(): Observable<Configuracao> {
    return this.http.get<Configuracao>('/api/configuracao');
  }

  informarConfiguracao(corpo: ConfiguracaoRequest): Observable<Configuracao> {
    return this.http.put<Configuracao>('/api/configuracao', corpo);
  }
}
