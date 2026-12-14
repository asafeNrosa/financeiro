import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Abas } from '../../shared/abas';

@Component({
  selector: 'app-cadastros',
  imports: [Abas, RouterOutlet],
  template: `
    <h1>Cadastros</h1>
    <app-abas rotulo="Cadastros" [abas]="abas" />
    <router-outlet />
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
