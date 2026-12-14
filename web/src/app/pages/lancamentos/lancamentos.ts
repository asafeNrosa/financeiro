import { Component, computed, input, linkedSignal, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { lerPeriodo } from '../../core/periodo';
import { Abas } from '../../shared/abas';
import { SeletorDeMes } from '../../shared/seletor-de-mes';
import { ListaDoMes } from './lista-do-mes';

/** RF-12: lançamentos do mês, em abas por tipo. O mês fica no endereço (D-58). */
@Component({
  selector: 'app-lancamentos',
  imports: [Abas, RouterOutlet, SeletorDeMes],
  template: `
    <h1>Lançamentos</h1>
    <app-abas rotulo="Tipo de lançamento" [abas]="abas" />
    <app-seletor-de-mes [periodo]="periodo()" />
    <p class="espera" role="status">
      @if (esperando()) {
        Aguarde: a gravação ainda não terminou.
      }
    </p>
    <router-outlet (activate)="aba.set($event)" />
  `,
  styles: `
    .espera {
      margin: 0 0 0.75rem;
      font-weight: 600;
    }

    .espera:empty {
      margin: 0;
    }
  `,
})
export class Lancamentos {
  readonly ano = input<string>();
  readonly mes = input<string>();
  protected readonly periodo = computed(() => lerPeriodo(this.ano(), this.mes()));

  protected readonly abas = [
    { rota: 'saidas', texto: 'Saídas' },
    { rota: 'entradas', texto: 'Entradas' },
    { rota: 'depositos', texto: 'Depósitos' },
    { rota: 'transferencias', texto: 'Transferências' },
  ];

  protected readonly aba = signal<ListaDoMes<{ id: number }> | null>(null);
  private readonly gravando = computed(() => this.aba()?.gravando() ?? false);
  /** Tentou sair durante a gravação; some quando ela termina. */
  protected readonly esperando = linkedSignal({
    source: this.gravando,
    computation: () => false,
  });

  /** Sair antes da resposta tiraria da tela a confirmação ou a recusa da API (D-64). */
  podeSair(): boolean {
    const gravando = this.gravando();
    this.esperando.set(gravando);
    return !gravando;
  }
}
