import { Routes } from '@angular/router';
import { ESPERA_A_GRAVACAO } from '../../shared/espera-da-gravacao';
import { Depositos } from './depositos/depositos';
import { Entradas } from './entradas/entradas';
import { Lancamentos } from './lancamentos';
import { Saidas } from './saidas/saidas';
import { Transferencias } from './transferencias/transferencias';

export const lancamentosRoutes: Routes = [
  {
    path: '',
    component: Lancamentos,
    ...ESPERA_A_GRAVACAO,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'saidas' },
      { path: 'saidas', title: 'Saídas do mês · Financeiro', component: Saidas },
      { path: 'entradas', title: 'Entradas do mês · Financeiro', component: Entradas },
      { path: 'depositos', title: 'Depósitos do mês · Financeiro', component: Depositos },
      {
        path: 'transferencias',
        title: 'Transferências do mês · Financeiro',
        component: Transferencias,
      },
    ],
  },
];
