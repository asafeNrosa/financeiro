import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Uma célula de valor da planilha, ou a linha do cofrinho; `mes` é nulo nos saldos iniciais. */
export interface CelulaDaPlanilha {
  linha: number;
  celula: string;
  mes: number | null;
  descricao: string | null;
}

export interface LinhaImportada extends CelulaDaPlanilha {
  valor: number;
}

/** Já gravada com outro valor ou conta; nada foi alterado (D-53). */
export interface LinhaDivergente extends CelulaDaPlanilha {
  valorGravado: number;
  valorDaPlanilha: number;
  contaGravada: string;
  contaDaPlanilha: string | null;
}

/** `valor` é o texto da célula, que pode não ser um número (B-09). */
export interface LinhaIgnorada extends CelulaDaPlanilha {
  valor: string | null;
  motivo: string;
}

export interface RelatorioDaAba {
  aba: string;
  lidas: number;
  importadas: LinhaImportada[];
  jaImportadas: LinhaImportada[];
  divergentes: LinhaDivergente[];
  ignoradas: LinhaIgnorada[];
  avisos: string[];
}

export interface RelatorioDaImportacao {
  ano: number;
  totalLidas: number;
  totalImportadas: number;
  totalJaImportadas: number;
  totalDivergentes: number;
  totalIgnoradas: number;
  abas: RelatorioDaAba[];
  avisos: string[];
}

/** Importação da planilha (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class ImportacaoApi {
  private readonly http = inject(HttpClient);

  /** O que faltar não é enviado, e quem recusa é a API (D-55). */
  importar(ano: number | null, arquivo: File | null): Observable<RelatorioDaImportacao> {
    const corpo = new FormData();
    if (arquivo) {
      corpo.append('arquivo', arquivo);
    }
    return this.http.post<RelatorioDaImportacao>('/api/importacao', corpo, {
      params: ano === null ? {} : { ano },
    });
  }
}
