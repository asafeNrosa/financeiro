import { Component, input } from '@angular/core';

@Component({
  selector: 'app-em-construcao',
  template: `
    <h1>{{ titulo() }}</h1>
    <p class="cartao">Esta tela está em construção.</p>
  `,
})
export class EmConstrucao {
  /** Vem do `data` da rota. */
  readonly titulo = input.required<string>();
}
