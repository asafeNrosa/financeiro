import { Component, computed, input } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { lerPeriodo } from '../../core/periodo';
import { Abas } from '../../shared/abas';
import { AvisoDeEspera, TelaDeAbasQueGrava } from '../../shared/espera-da-gravacao';
import { SeletorDeMes } from '../../shared/seletor-de-mes';

/** RF-12: lançamentos do mês, em abas por tipo. O mês fica no endereço (D-58). */
@Component({
  selector: 'app-lancamentos',
  imports: [Abas, AvisoDeEspera, RouterOutlet, SeletorDeMes],
  template: `
    <h1>Lançamentos</h1>
    <app-abas rotulo="Tipo de lançamento" [abas]="abas" />
    <app-seletor-de-mes [periodo]="periodo()" />
    <app-aviso-de-espera [esperando]="esperando()" />
    <router-outlet (activate)="aba.set($event)" />
  `,
})
export class Lancamentos extends TelaDeAbasQueGrava {
  readonly ano = input<string>();
  readonly mes = input<string>();
  protected readonly periodo = computed(() => lerPeriodo(this.ano(), this.mes()));

  protected readonly abas = [
    { rota: 'saidas', texto: 'Saídas' },
    { rota: 'entradas', texto: 'Entradas' },
    { rota: 'depositos', texto: 'Depósitos' },
    { rota: 'transferencias', texto: 'Transferências' },
  ];
}
