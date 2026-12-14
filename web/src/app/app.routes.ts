import { Routes } from '@angular/router';
import { Inicio } from './pages/inicio/inicio';
import { ESPERA_A_GRAVACAO } from './shared/espera-da-gravacao';

export const routes: Routes = [
  { path: '', pathMatch: 'full', title: 'Início · Financeiro', component: Inicio },
  {
    path: 'painel',
    title: 'Painel · Financeiro',
    loadComponent: () => import('./pages/painel/painel').then((arquivo) => arquivo.Painel),
  },
  {
    path: 'lancar',
    loadChildren: () =>
      import('./pages/lancar/lancar.routes').then((arquivo) => arquivo.lancarRoutes),
  },
  {
    path: 'lancamentos',
    loadChildren: () =>
      import('./pages/lancamentos/lancamentos.routes').then((arquivo) => arquivo.lancamentosRoutes),
  },
  {
    path: 'contas',
    loadChildren: () =>
      import('./pages/contas/contas.routes').then((arquivo) => arquivo.contasRoutes),
  },
  {
    path: 'cadastros',
    loadChildren: () =>
      import('./pages/cadastros/cadastros.routes').then((arquivo) => arquivo.cadastrosRoutes),
  },
  {
    path: 'virar-ano',
    title: 'Virar o ano · Financeiro',
    ...ESPERA_A_GRAVACAO,
    loadComponent: () => import('./pages/virar-ano/virar-ano').then((arquivo) => arquivo.VirarAno),
  },
  {
    path: 'importar',
    title: 'Importar planilha · Financeiro',
    ...ESPERA_A_GRAVACAO,
    loadComponent: () => import('./pages/importar/importar').then((arquivo) => arquivo.Importar),
  },
  { path: '**', redirectTo: '' },
];
