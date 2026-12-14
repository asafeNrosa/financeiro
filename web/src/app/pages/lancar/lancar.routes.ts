import { Routes } from '@angular/router';
import { ESPERA_A_GRAVACAO } from '../../shared/espera-da-gravacao';
import { LancarDeposito } from './deposito/lancar-deposito';
import { LancarEntrada } from './entrada/lancar-entrada';
import { Lancar } from './lancar';
import { LancarSaida } from './saida/lancar-saida';
import { LancarTransferencia } from './transferencia/lancar-transferencia';

export const lancarRoutes: Routes = [
  {
    path: '',
    component: Lancar,
    ...ESPERA_A_GRAVACAO,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'saida' },
      { path: 'saida', title: 'Lançar saída · Financeiro', component: LancarSaida },
      { path: 'entrada', title: 'Lançar entrada · Financeiro', component: LancarEntrada },
      { path: 'deposito', title: 'Lançar depósito · Financeiro', component: LancarDeposito },
      {
        path: 'transferencia',
        title: 'Lançar transferência · Financeiro',
        component: LancarTransferencia,
      },
    ],
  },
];
