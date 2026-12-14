import { Component, input, output } from '@angular/core';

/** Sucesso da última ação, carregamento e falha ao carregar a lista. */
@Component({
  selector: 'app-avisos-da-lista',
  template: `
    <p class="sucesso" role="status">{{ sucesso() }}</p>
    @if (erro()) {
      <p class="aviso erro" role="alert">{{ erro() }}</p>
      <button class="botao" type="button" (click)="tentarDeNovo.emit()">Tentar de novo</button>
    } @else if (carregando()) {
      <p>Carregando…</p>
    }
  `,
  styles: `
    :host {
      display: block;
      margin: 1rem 0;
    }
  `,
})
export class AvisosDaLista {
  readonly sucesso = input.required<string>();
  readonly erro = input.required<string>();
  readonly carregando = input.required<boolean>();
  readonly tentarDeNovo = output();
}
