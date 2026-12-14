import { Routes } from '@angular/router';
import { Depositos } from './depositos/depositos';
import { Entradas } from './entradas/entradas';
import { Lancamentos } from './lancamentos';
import { Saidas } from './saidas/saidas';
import { Transferencias } from './transferencias/transferencias';

export const lancamentosRoutes: Routes = [
  {
    path: '',
    component: Lancamentos,
    canDeactivate: [(tela: Lancamentos) => tela.podeSair()],
    // Trocar de mês ou de aba também é sair (D-64).
    runGuardsAndResolvers: 'always',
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
