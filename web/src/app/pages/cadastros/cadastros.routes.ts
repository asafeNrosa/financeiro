import { Routes } from '@angular/router';
import { ESPERA_A_GRAVACAO } from '../../shared/espera-da-gravacao';
import { Cadastros } from './cadastros';
import { Cartoes } from './cartoes/cartoes';
import { Categorias } from './categorias/categorias';
import { Cofrinhos } from './cofrinhos/cofrinhos';
import { SaldoInicial } from './saldo-inicial/saldo-inicial';

export const cadastrosRoutes: Routes = [
  {
    path: '',
    component: Cadastros,
    ...ESPERA_A_GRAVACAO,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'categorias' },
      { path: 'categorias', title: 'Categorias · Financeiro', component: Categorias },
      { path: 'cofrinhos', title: 'Cofrinhos · Financeiro', component: Cofrinhos },
      { path: 'cartoes', title: 'Cartões · Financeiro', component: Cartoes },
      { path: 'saldo-inicial', title: 'Saldo inicial · Financeiro', component: SaldoInicial },
    ],
  },
];
