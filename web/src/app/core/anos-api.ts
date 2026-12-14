import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** O que a virada criou para uma conta recorrente. */
export interface SerieEstendida {
  serieId: number;
  descricao: string;
  saidasCriadas: number;
  primeiraData: string;
  ultimaData: string;
}

/** Só traz as contas que ganharam saídas; repetir a virada devolve zero (D-47, D-48). */
export interface ViradaDeAno {
  ano: number;
  totalDeSaidas: number;
  series: SerieEstendida[];
}

/** Virada de ano (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class AnosApi {
  private readonly http = inject(HttpClient);

  virar(ano: number): Observable<ViradaDeAno> {
    return this.http.post<ViradaDeAno>(`/api/anos/${ano}/virar`, null);
  }
}
