import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Abas } from '../../shared/abas';

@Component({
  selector: 'app-lancar',
  imports: [Abas, RouterOutlet],
  template: `
    <h1>Lançar</h1>
    <app-abas rotulo="Tipo de lançamento" [abas]="abas" />
    <router-outlet />
  `,
})
export class Lancar {
  protected readonly abas = [
    { rota: 'saida', texto: 'Saída' },
    { rota: 'entrada', texto: 'Entrada' },
    { rota: 'deposito', texto: 'Depósito em cofrinho' },
    { rota: 'transferencia', texto: 'Transferência' },
  ];
}
