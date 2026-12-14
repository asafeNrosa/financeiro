import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { lerMensagem } from '../../../core/envio';
import { PainelApi, Series } from '../../../core/painel-api';
import { FiltrosDoPainel } from '../filtros-do-painel';
import { Grafico } from './grafico';
import { montarGraficos } from './montagem';

/** RF-17 e H-12: os 7 gráficos do ano, com os mesmos filtros dos indicadores (D-44, D-61). */
@Component({
  selector: 'app-graficos',
  imports: [Grafico],
  template: `
    <h2>Gráficos de {{ filtros().ano }}</h2>
    <p>Mostram o ano inteiro: o mês e a posição não mudam os gráficos.</p>
    @if (erro()) {
      <p class="aviso erro" role="alert">Os gráficos não carregaram. {{ erro() }}</p>
      <button
        class="botao"
        type="button"
        aria-label="Tentar de novo os gráficos"
        (click)="carregar()"
      >
        Tentar de novo
      </button>
    } @else if (graficos(); as lista) {
      <div class="grade">
        @for (dados of lista; track dados.id) {
          <app-grafico
            [dados]="dados"
            [ano]="filtros().ano"
            [class.largo]="dados.tipo === 'empilhadas'"
          />
        }
      </div>
    } @else {
      <p role="status">Carregando os gráficos…</p>
    }
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 1.5rem;
    }

    .grade {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(26rem, 100%), 1fr));
      gap: 1rem;
    }

    .largo {
      grid-column: 1 / -1;
    }
  `,
})
export class Graficos {
  private readonly api = inject(PainelApi);
  protected readonly filtros = inject(FiltrosDoPainel).filtrosDoAno;
  private consulta?: Subscription;

  /** Nulas enquanto a resposta dos filtros atuais não chega. */
  private readonly series = signal<Series | null>(null);
  protected readonly graficos = computed(() => {
    const series = this.series();
    return series && montarGraficos(series);
  });
  protected readonly erro = signal('');

  constructor() {
    effect(() => {
      this.filtros();
      untracked(() => this.carregar());
    });
  }

  /** Uma consulta nova cancela a anterior, como nos indicadores (D-60). */
  protected carregar(): void {
    this.consulta?.unsubscribe();
    this.series.set(null);
    this.erro.set('');
    this.consulta = this.api.obterSeries(this.filtros()).subscribe({
      next: (series) => this.series.set(series),
      error: (erro: unknown) => this.erro.set(lerMensagem(erro)),
    });
  }
}
