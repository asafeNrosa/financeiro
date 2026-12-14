import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Abas } from '../../shared/abas';
import { AvisoDeEspera, TelaDeAbasQueGrava } from '../../shared/espera-da-gravacao';

@Component({
  selector: 'app-lancar',
  imports: [Abas, AvisoDeEspera, RouterOutlet],
  template: `
    <h1>Lançar</h1>
    <app-abas rotulo="Tipo de lançamento" [abas]="abas" />
    <app-aviso-de-espera [esperando]="esperando()" />
    <router-outlet (activate)="aba.set($event)" />
  `,
})
export class Lancar extends TelaDeAbasQueGrava {
  protected readonly abas = [
    { rota: 'saida', texto: 'Saída' },
    { rota: 'entrada', texto: 'Entrada' },
    { rota: 'deposito', texto: 'Depósito em cofrinho' },
    { rota: 'transferencia', texto: 'Transferência' },
  ];
}
