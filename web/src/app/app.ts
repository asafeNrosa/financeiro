import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App {
  protected readonly menu = [
    { rota: '/', texto: 'Início' },
    { rota: '/painel', texto: 'Painel' },
    { rota: '/lancar', texto: 'Lançar' },
    { rota: '/lancamentos', texto: 'Lançamentos' },
    { rota: '/contas', texto: 'Contas e faturas' },
    { rota: '/cadastros', texto: 'Cadastros' },
    { rota: '/virar-ano', texto: 'Virar o ano' },
    { rota: '/importar', texto: 'Importar planilha' },
  ];
}
