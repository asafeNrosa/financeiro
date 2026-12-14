import { Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

export interface Aba {
  rota: string;
  texto: string;
}

/** Barra de abas de uma tela com rotas filhas. Mantém o que estiver no endereço, como o mês (D-58). */
@Component({
  selector: 'app-abas',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav [attr.aria-label]="rotulo()">
      @for (aba of abas(); track aba.rota) {
        <a
          [routerLink]="aba.rota"
          queryParamsHandling="preserve"
          routerLinkActive="ativo"
          ariaCurrentWhenActive="page"
          >{{ aba.texto }}</a
        >
      }
    </nav>
  `,
  styles: `
    nav {
      display: flex;
      flex-wrap: wrap;
      gap: 0.25rem;
      margin: 1rem 0 1.5rem;
      border-bottom: 1px solid var(--borda);
    }

    a {
      min-height: var(--alvo);
      padding: 0.5rem 1rem;
      border-bottom: 3px solid transparent;
      text-decoration: none;
    }

    a.ativo {
      border-bottom-color: var(--azul-medio);
      color: var(--azul-petroleo);
      font-weight: 600;
    }

    @media (max-width: 639.98px) {
      a {
        padding-inline: 0.6rem;
      }
    }
  `,
})
export class Abas {
  readonly rotulo = input.required<string>();
  readonly abas = input.required<readonly Aba[]>();
}
