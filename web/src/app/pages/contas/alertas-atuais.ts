import { Injectable, computed, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { Alerta, ContasApi } from '../../core/contas-api';
import { lerMensagem } from '../../core/envio';

/**
 * Alertas da API, compartilhados pelo quadro e pelas abas (D-59). A classificação vem pronta:
 * aqui nenhuma data é comparada (C-08).
 */
@Injectable()
export class AlertasAtuais {
  private readonly api = inject(ContasApi);
  private consulta?: Subscription;

  /** Nulo enquanto não há resposta, ou depois de uma falha: alerta antigo pode não valer mais. */
  readonly lista = signal<Alerta[] | null>(null);
  readonly erro = signal('');

  private readonly porConta = computed(
    () => new Map(this.lista()?.map((alerta) => [alerta.saidaId, alerta])),
  );

  constructor() {
    this.carregar();
  }

  carregar(): void {
    this.consulta?.unsubscribe();
    this.erro.set('');
    this.consulta = this.api.listarAlertas().subscribe({
      next: (alertas) => this.lista.set(alertas),
      error: (erro: unknown) => {
        this.lista.set(null);
        this.erro.set(lerMensagem(erro));
      },
    });
  }

  daConta(saidaId: number): Alerta | undefined {
    return this.porConta().get(saidaId);
  }

  daFatura(cartaoId: number, mesReferencia: string): Alerta | undefined {
    return this.lista()?.find(
      (alerta) => alerta.cartaoId === cartaoId && alerta.mesReferencia === mesReferencia,
    );
  }
}
