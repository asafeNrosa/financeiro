import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { CadastrosApi, Cofrinho, SaldoDoCofrinho as Saldo } from '../../../core/cadastros-api';
import { hoje, lerData } from '../../../core/datas';
import { lerMensagem } from '../../../core/envio';
import { escreverPercentual, escreverReais } from '../../../core/numeros';

/** RN-06 e RN-07: saldo até hoje e percentual da meta de um cofrinho, calculados pela API (D-04, D-69). */
@Component({
  selector: 'app-saldo-do-cofrinho',
  template: `
    @if (erro()) {
      <p class="erro" role="alert">{{ erro() }}</p>
      <button
        class="botao secundario"
        type="button"
        [attr.aria-label]="'Tentar de novo o saldo de ' + cofrinho().nome"
        (click)="carregar()"
      >
        Tentar de novo
      </button>
    } @else if (saldo(); as atual) {
      <span [class.erro]="atual.saldo < 0">{{ escreverReais(atual.saldo) }}</span>&ngsp;
      @if (cofrinho().meta === 0) {
        <small>Sem meta</small>
      } @else {
        <!-- O próprio elemento limita a barra entre vazia e cheia; o texto mostra o valor inteiro. -->
        <progress aria-hidden="true" max="1" [value]="atual.percentualMeta"></progress>
        <small>{{ escreverPercentual(atual.percentualMeta) }} da meta</small>
      }
    } @else {
      <small>Carregando…</small>
    }
  `,
  styles: `
    p {
      min-width: 12rem;
      margin: 0 0 0.5rem;
      white-space: normal;
    }

    small,
    progress {
      display: block;
    }

    progress {
      width: 100%;
      min-width: 7rem;
      height: 0.6rem;
      margin: 0.25rem 0;
      accent-color: var(--azul-medio);
    }
  `,
})
export class SaldoDoCofrinho {
  /** Cada consulta da lista traz um objeto novo, e o saldo é consultado de novo com ele. */
  readonly cofrinho = input.required<Cofrinho>();

  private readonly api = inject(CadastrosApi);
  private consulta?: Subscription;

  /** Nulo enquanto a resposta não chega. */
  protected readonly saldo = signal<Saldo | null>(null);
  protected readonly erro = signal('');

  protected readonly escreverReais = escreverReais;
  protected readonly escreverPercentual = escreverPercentual;

  constructor() {
    effect((aoTrocar) => {
      this.cofrinho();
      untracked(() => this.carregar());
      aoTrocar(() => this.consulta?.unsubscribe());
    });
  }

  protected carregar(): void {
    this.saldo.set(null);
    this.erro.set('');
    this.consulta = this.api.obterSaldoDoCofrinho(this.cofrinho().id, lerData(hoje())!).subscribe({
      next: (saldo) => this.saldo.set(saldo),
      error: (erro: unknown) => this.erro.set(lerMensagem(erro)),
    });
  }
}
