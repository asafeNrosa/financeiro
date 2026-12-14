import { Component, ElementRef, signal, viewChild } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

@Component({
  selector: 'app-root',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  templateUrl: './app.html',
  styleUrl: './app.css',
  host: {
    '(document:keydown.escape)': 'fecharMenu()',
    '(document:pointerdown)': 'aoTocar($event)',
  },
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

  /** Só vale nas telas menores: no computador o menu está sempre à vista (D-64). */
  protected readonly menuAberto = signal(false);
  private readonly cabecalho = viewChild.required<ElementRef<HTMLElement>>('cabecalho');
  private readonly botaoDoMenu = viewChild.required<ElementRef<HTMLElement>>('botaoDoMenu');

  /** O foco volta ao botão, porque o item focado some da tela. */
  protected fecharMenu(): void {
    if (this.menuAberto()) {
      this.menuAberto.set(false);
      this.botaoDoMenu().nativeElement.focus();
    }
  }

  /** Tocar fora fecha, sem tirar o foco do que foi tocado. */
  protected aoTocar({ target }: Event): void {
    if (!this.temNoCabecalho(target)) {
      this.menuAberto.set(false);
    }
  }

  /** Sair da lista com Tab fecha, para ela não cobrir o que recebeu o foco. */
  protected aoPerderOFoco({ relatedTarget }: FocusEvent): void {
    if (relatedTarget && !this.temNoCabecalho(relatedTarget)) {
      this.menuAberto.set(false);
    }
  }

  private temNoCabecalho(alvo: EventTarget | null): boolean {
    return this.cabecalho().nativeElement.contains(alvo as Node | null);
  }
}
