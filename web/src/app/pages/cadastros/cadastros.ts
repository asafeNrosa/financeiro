import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-cadastros',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <h1>Cadastros</h1>
    <nav aria-label="Cadastros">
      @for (aba of abas; track aba.rota) {
        <a [routerLink]="aba.rota" routerLinkActive="ativo" ariaCurrentWhenActive="page">{{
          aba.texto
        }}</a>
      }
    </nav>
    <router-outlet />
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
      padding: 0.5rem 1rem;
      border-bottom: 3px solid transparent;
      text-decoration: none;
    }

    a.ativo {
      border-bottom-color: var(--azul-medio);
      color: var(--azul-petroleo);
      font-weight: 600;
    }
  `,
})
export class Cadastros {
  protected readonly abas = [
    { rota: 'categorias', texto: 'Categorias' },
    { rota: 'cofrinhos', texto: 'Cofrinhos' },
    { rota: 'cartoes', texto: 'Cartões' },
    { rota: 'saldo-inicial', texto: 'Saldo inicial' },
  ];
}
