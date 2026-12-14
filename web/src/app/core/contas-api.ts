import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Periodo } from './periodo';

/** Classificação feita pela API (RN-17, D-46). A tela só escolhe a cor e o rótulo. */
export type TipoDeAlerta = 'vencida' | 'vence-em-breve' | 'saldo-negativo';

export const ROTULO_DO_ALERTA: Record<TipoDeAlerta, string> = {
  vencida: 'Vencida',
  'vence-em-breve': 'Vence em breve',
  'saldo-negativo': 'Saldo negativo',
};

/** Só vêm preenchidos os campos do que gerou o alerta: conta, fatura ou saldo (D-46). */
export interface Alerta {
  tipo: TipoDeAlerta;
  mensagem: string;
  vencimento: string | null;
  saidaId: number | null;
  cartaoId: number | null;
  mesReferencia: string | null;
}

export interface CompraDaFatura {
  id: number;
  data: string;
  descricao: string;
  categoriaId: number;
  valor: number;
  serieId: number | null;
  numeroParcela: number | null;
}

/** Fatura de um mês de referência. Cartão sem dias vem sem fechamento e vencimento (D-41). */
export interface Fatura {
  cartaoId: number;
  mesReferencia: string;
  total: number;
  fechamento: string | null;
  vencimento: string | null;
  paga: boolean;
  dataPagamento: string | null;
  compras: CompraDaFatura[];
}

/** Endpoints de alertas e faturas (seção 5 do plano). */
@Injectable({ providedIn: 'root' })
export class ContasApi {
  private readonly http = inject(HttpClient);

  listarAlertas(): Observable<Alerta[]> {
    return this.http.get<Alerta[]>('/api/alertas');
  }

  /** Com o mês, vem uma fatura ou nenhuma: mês sem compras não tem fatura (D-41). */
  listarFaturas(cartaoId: number, { ano, mes }: Periodo): Observable<Fatura[]> {
    return this.http.get<Fatura[]>(`/api/cartoes/${cartaoId}/faturas`, { params: { ano, mes } });
  }

  /** Não muda saldo nenhum: só tira o alerta (PA-12, D-41). */
  pagarFatura(
    { cartaoId, mesReferencia }: Fatura,
    dataPagamento: string | null,
  ): Observable<Fatura> {
    const mes = mesReferencia.slice(0, 7); // aaaa-MM
    return this.http.post<Fatura>(`/api/cartoes/${cartaoId}/faturas/${mes}/pagar`, {
      dataPagamento,
    });
  }
}
