import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Abas } from '../../shared/abas';
import { AvisoDeEspera, TelaDeAbasQueGrava } from '../../shared/espera-da-gravacao';

@Component({
  selector: 'app-cadastros',
  imports: [Abas, AvisoDeEspera, RouterOutlet],
  template: `
    <h1>Cadastros</h1>
    <app-abas rotulo="Cadastros" [abas]="abas" />
    <app-aviso-de-espera [esperando]="esperando()" />
    <router-outlet (activate)="aba.set($event)" />
  `,
})
export class Cadastros extends TelaDeAbasQueGrava {
  protected readonly abas = [
    { rota: 'categorias', texto: 'Categorias' },
    { rota: 'cofrinhos', texto: 'Cofrinhos' },
    { rota: 'cartoes', texto: 'Cartões' },
    { rota: 'saldo-inicial', texto: 'Saldo inicial' },
  ];
}
