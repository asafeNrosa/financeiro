import { Component, computed, input } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { lerPeriodo } from '../../core/periodo';
import { Abas } from '../../shared/abas';
import { AvisoDeEspera, TelaDeAbasQueGrava } from '../../shared/espera-da-gravacao';
import { SeletorDeMes } from '../../shared/seletor-de-mes';
import { AlertasAtuais } from './alertas-atuais';
import { QuadroDeAlertas } from './quadro-de-alertas';

/** RF-08, RF-18 e RF-19: alertas, contas fixas e faturas (D-59). */
@Component({
  selector: 'app-contas',
  imports: [Abas, AvisoDeEspera, QuadroDeAlertas, RouterOutlet, SeletorDeMes],
  providers: [AlertasAtuais],
  template: `
    <h1>Contas e faturas</h1>
    <app-quadro-de-alertas />
    <app-abas rotulo="Contas e faturas" [abas]="abas" />
    <app-seletor-de-mes [periodo]="periodo()" />
    <app-aviso-de-espera [esperando]="esperando()" />
    <router-outlet (activate)="aba.set($event)" />
  `,
})
export class Contas extends TelaDeAbasQueGrava {
  readonly ano = input<string>();
  readonly mes = input<string>();
  protected readonly periodo = computed(() => lerPeriodo(this.ano(), this.mes()));

  protected readonly abas = [
    { rota: 'fixas', texto: 'Contas fixas' },
    { rota: 'faturas', texto: 'Faturas' },
  ];
}
