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
});
