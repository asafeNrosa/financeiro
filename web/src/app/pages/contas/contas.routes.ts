import { Routes } from '@angular/router';
import { Contas } from './contas';
import { Faturas } from './faturas/faturas';
import { ContasFixas } from './fixas/contas-fixas';

export const contasRoutes: Routes = [
  {
    path: '',
    component: Contas,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'fixas' },
      { path: 'fixas', title: 'Contas fixas · Financeiro', component: ContasFixas },
      { path: 'faturas', title: 'Faturas · Financeiro', component: Faturas },
    ],
  },
];
