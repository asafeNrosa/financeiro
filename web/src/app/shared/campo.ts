import { Component, input } from '@angular/core';

/** Rótulo, controle (projetado), ajuda e erro de um campo. O `label` envolve o controle. */
@Component({
  selector: 'app-campo',
  template: `
    <label>
      <span class="rotulo">{{ rotulo() }}</span>
      <ng-content />
      @if (ajuda()) {
        <small>{{ ajuda() }}</small>
      }
      @if (erro()) {
        <span class="erro" role="alert">{{ erro() }}</span>
      }
    </label>
  `,
  styles: `
    label {
      display: grid;
      gap: 0.25rem;
    }

    .rotulo {
      font-weight: 600;
    }

    small {
      color: var(--texto-suave);
    }
  `,
})
export class Campo {
  readonly rotulo = input.required<string>();
  readonly ajuda = input('');
  readonly erro = input<string | undefined>();
}
