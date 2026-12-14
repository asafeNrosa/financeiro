import { Route, Routes } from '@angular/router';
import { Inicio } from './pages/inicio/inicio';

/** Tela que ainda não existe; cada tarefa da Fase 8 troca a sua pela tela real (D-54). */
function emConstrucao(path: string, titulo: string): Route {
  return {
    path,
    title: `${titulo} · Financeiro`,
    data: { titulo },
    loadComponent: () =>
      import('./pages/em-construcao/em-construcao').then((arquivo) => arquivo.EmConstrucao),
  };
}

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
  emConstrucao('virar-ano', 'Virar o ano'),
  emConstrucao('importar', 'Importar planilha'),
  { path: '**', redirectTo: '' },
];
