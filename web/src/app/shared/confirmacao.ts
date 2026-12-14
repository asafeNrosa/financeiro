import { Component, input, output } from '@angular/core';
import { Envio } from '../core/envio';
import { FocoInicial } from './foco-inicial';

/** Confirmação na própria linha (D-55). Recusada pela API, mostra a mensagem no lugar da pergunta. */
@Component({
  selector: 'app-confirmacao',
  imports: [FocoInicial],
  template: `
    @if (envio().mensagem()) {
      <p class="aviso erro" role="alert">{{ envio().mensagem() }}</p>
    } @else {
      <p>{{ pergunta() }}</p>
    }
    <div class="acoes">
      <ng-content />
      @if (!envio().mensagem()) {
        <button
          class="botao perigo"
          type="button"
          [disabled]="envio().enviando()"
          (click)="confirmar.emit()"
        >
          {{ acao() }}
        </button>
      }
      <button
        class="botao secundario"
        type="button"
        appFocoInicial
        [disabled]="envio().enviando()"
        (click)="cancelar.emit()"
      >
        {{ envio().mensagem() ? 'Fechar' : 'Cancelar' }}
      </button>
    </div>
  `,
})
export class Confirmacao {
  readonly pergunta = input.required<string>();
  readonly acao = input.required<string>();
  readonly envio = input.required<Envio>();
  readonly confirmar = output();
  readonly cancelar = output();
}
