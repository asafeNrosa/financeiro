import { Component, Directive, Signal, computed, input, linkedSignal, signal } from '@angular/core';
import { Route } from '@angular/router';

/** Aviso de quem tentou sair durante uma gravação (D-64, D-66). */
@Component({
  selector: 'app-aviso-de-espera',
  template: `
    <p role="status">
      @if (esperando()) {
        Aguarde: a gravação ainda não terminou.
      }
    </p>
  `,
  styles: `
    :host {
      display: block;
    }

    p {
      margin: 0 0 0.75rem;
      font-weight: 600;
    }

    p:empty {
      margin: 0;
    }
  `,
})
export class AvisoDeEspera {
  readonly esperando = input.required<boolean>();
}

/**
 * Tela que não deixa sair enquanto uma gravação não termina: sair antes da resposta tiraria da tela
 * a confirmação ou a recusa da API (D-64, D-66). Precisa do `ESPERA_A_GRAVACAO` na rota dela.
 */
@Directive()
export abstract class TelaQueGrava {
  /** Enviou e ainda não teve resposta. */
  abstract readonly gravando: Signal<boolean>;

  /** Tentou sair durante a gravação; some quando ela termina. */
  protected readonly esperando = linkedSignal({
    source: () => this.gravando(),
    computation: () => false,
  });

  podeSair(): boolean {
    const gravando = this.gravando();
    this.esperando.set(gravando);
    return !gravando;
  }
}

/** Tela com abas: quem grava é a aba aberta, informada pelo `(activate)` do `router-outlet`. */
@Directive()
export abstract class TelaDeAbasQueGrava extends TelaQueGrava {
  protected readonly aba = signal<Pick<TelaQueGrava, 'gravando'> | null>(null);
  override readonly gravando = computed(() => this.aba()?.gravando() ?? false);
}

/** O que a rota de uma `TelaQueGrava` precisa ter. */
export const ESPERA_A_GRAVACAO: Pick<Route, 'canDeactivate' | 'runGuardsAndResolvers'> = {
  canDeactivate: [(tela: TelaQueGrava) => tela.podeSair()],
  // Trocar de mês, de cartão ou de aba também é sair.
  runGuardsAndResolvers: 'always',
};
