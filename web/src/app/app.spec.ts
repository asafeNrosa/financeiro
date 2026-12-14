import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { App } from './app';
import { routes } from './app.routes';

describe('App', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(routes, withComponentInputBinding()),
      ],
    });
  });

  async function abrir(url: string) {
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('T40_Menu_CadaItemAbreATelaComOMesmoNome', async () => {
    const tela = await abrir('/');
    const itens = [...tela.querySelectorAll<HTMLAnchorElement>('nav a')].map((link) => ({
      rota: link.getAttribute('href')!,
      texto: link.textContent!.trim(),
    }));
    expect(itens.map((item) => item.texto)).toEqual([
      'Início',
      'Painel',
      'Lançar',
      'Lançamentos',
      'Contas e faturas',
      'Cadastros',
      'Virar o ano',
      'Importar planilha',
    ]);

    for (const { rota, texto } of itens) {
      const aberta = await abrir(rota);
      expect(aberta.querySelector('main h1')?.textContent).toBe(texto);
      expect(aberta.querySelector('nav a[aria-current="page"]')?.textContent?.trim()).toBe(texto);
    }
  });

  it('T40_TelaInicial_AoAbrirChamaASaudeDaApi', async () => {
    await abrir('/');

    const chamada = TestBed.inject(HttpTestingController).expectOne('/api/saude');
    expect(chamada.request.method).toBe('GET');
  });

  it('T40_EnderecoDesconhecido_VoltaParaOInicio', async () => {
    const tela = await abrir('/nao-existe');

    expect(TestBed.inject(Router).url).toBe('/');
    expect(tela.querySelector('main h1')?.textContent).toBe('Início');
  });

  describe('T48_Menu', () => {
    async function abrirMenu() {
      const fixture = TestBed.createComponent(App);
      await TestBed.inject(Router).navigateByUrl('/');
      await fixture.whenStable();
      const tela = fixture.nativeElement as HTMLElement;
      document.body.appendChild(tela); // sem isso, o foco não funciona
      const botao = tela.querySelector<HTMLButtonElement>('header button')!;
      botao.style.display = 'block'; // o jsdom usa o CSS de computador, que o esconde
      const nav = tela.querySelector('nav')!;
      return {
        tela,
        botao,
        nav,
        esperar: () => fixture.whenStable(),
        situacao: () => [botao.getAttribute('aria-expanded'), nav.classList.contains('aberto')],
        clicar: async () => {
          botao.click();
          await fixture.whenStable();
        },
      };
    }
    afterEach(() => document.body.replaceChildren());

    it('T48_Menu_ComecaFechado_EOBotaoAbreEFecha', async () => {
      const menu = await abrirMenu();
      expect(menu.botao.textContent!.trim()).toBe('Menu');
      expect(menu.botao.getAttribute('aria-controls')).toBe(menu.nav.id);
      expect(menu.situacao()).toEqual(['false', false]);

      await menu.clicar();
      expect(menu.situacao()).toEqual(['true', true]);
      await menu.clicar();
      expect(menu.situacao()).toEqual(['false', false]);
    });

    it('T48_Menu_EscolherUmItem_AbreATelaEFecha', async () => {
      const menu = await abrirMenu();
      await menu.clicar();
      menu.nav.querySelector<HTMLAnchorElement>('a[href="/virar-ano"]')!.click();
      await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/virar-ano'));
      await menu.esperar();

      expect(menu.situacao()).toEqual(['false', false]);
    });

    it('T48_Menu_Esc_FechaEDevolveOFocoAoBotao', async () => {
      const menu = await abrirMenu();
      await menu.clicar();
      menu.nav.querySelector('a')!.focus();
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
      await menu.esperar();

      expect(menu.situacao()).toEqual(['false', false]);
      expect(document.activeElement).toBe(menu.botao);
    });

    it('T48_Menu_TocarForaOuSairComTab_Fecha_EDentroNao', async () => {
      const menu = await abrirMenu();
      const principal = menu.tela.querySelector('main')!;
      const tocar = (alvo: Element) =>
        alvo.dispatchEvent(new Event('pointerdown', { bubbles: true }));
      await menu.clicar();
      tocar(menu.nav);
      await menu.esperar();
      expect(menu.situacao()).toEqual(['true', true]);

      tocar(principal);
      await menu.esperar();
      expect(menu.situacao()).toEqual(['false', false]);

      await menu.clicar();
      menu.nav.dispatchEvent(
        new FocusEvent('focusout', { bubbles: true, relatedTarget: principal }),
      );
      await menu.esperar();
      expect(menu.situacao()).toEqual(['false', false]);
    });
  });
});
