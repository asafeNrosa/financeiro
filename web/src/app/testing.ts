import { Location } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import {
  Router,
  provideRouter,
  withComponentInputBinding,
  withRouterConfig,
} from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { formatoBrasileiro } from './app.config';
import { routes } from './app.routes';

/** Abre uma tela com a API simulada e devolve o que os testes usam para agir como a pessoa. */
export function abrirTela<T>(componente: Type<T>, entradas: Record<string, unknown> = {}) {
  TestBed.configureTestingModule({
    providers: [
      ...formatoBrasileiro,
      provideRouter([]),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });
  const http = TestBed.inject(HttpTestingController);
  const fixture = TestBed.createComponent(componente);
  for (const [nome, valor] of Object.entries(entradas)) {
    fixture.componentRef.setInput(nome, valor);
  }
  const tela = fixture.nativeElement as HTMLElement;
  document.body.appendChild(tela); // sem isso, o foco não funciona
  fixture.detectChanges();

  return {
    ...acoesNaTela(tela, http, () => fixture.detectChanges()),
    /** Troca uma entrada do componente, como o mês que vem do endereço. */
    mudar: (nome: string, valor: unknown) => {
      fixture.componentRef.setInput(nome, valor);
      fixture.detectChanges();
    },
  };
}

/** Abre um endereço com as rotas reais: a tela, as abas dela e o que fica no endereço. */
export async function abrirPagina(url: string) {
  TestBed.configureTestingModule({
    providers: [
      ...formatoBrasileiro,
      provideRouter(
        routes,
        withComponentInputBinding(),
        withRouterConfig({ canceledNavigationResolution: 'computed' }), // como no app.config
      ),
      provideHttpClient(),
      provideHttpClientTesting(),
    ],
  });
  const { fixture } = await RouterTestingHarness.create(url);
  const tela = fixture.nativeElement as HTMLElement;
  document.body.appendChild(tela);
  const acoes = acoesNaTela(tela, TestBed.inject(HttpTestingController), () =>
    fixture.detectChanges(),
  );

  return {
    ...acoes,
    endereco: () => TestBed.inject(Router).url,
    esperar: () => fixture.whenStable(),
    /** O "voltar" do navegador, que o roteador só trata no próximo ciclo. */
    voltar: async () => {
      TestBed.inject(Router).setUpLocationChangeListener();
      TestBed.inject(Location).back();
      await new Promise((continuar) => setTimeout(continuar, 20));
      await fixture.whenStable();
    },
    irPara: async (url: string) => {
      await TestBed.inject(Router).navigateByUrl(url);
      await fixture.whenStable();
    },
    rotulos: (seletor: string) =>
      [...tela.querySelectorAll(seletor)].map((e) => e.getAttribute('aria-label')),
    seguir: async (link: string) => {
      const alvo = [...tela.querySelectorAll('a')].find((a) => a.textContent?.trim() === link);
      if (!alvo) {
        throw new Error(`Link "${link}" não está na tela.`);
      }
      alvo.click();
      await fixture.whenStable();
    },
    /** Digita e sai do campo. */
    preencher: async (rotulo: string, valor: string) => {
      acoes.digitar(rotulo, valor);
      acoes.sairDoCampo(rotulo);
      await fixture.whenStable();
    },
    /** Texto de cada elemento, com as partes dele separadas por " | ". */
    partes: (seletor: string) =>
      [...tela.querySelectorAll(seletor)].map((e) =>
        [...e.children]
          .map((parte) => (parte.textContent ?? '').replace(/\s+/g, ' ').trim())
          .join(' | '),
      ),
    /** Classes do elemento que tem o texto, para conferir a cor do alerta. */
    classes: (seletor: string, texto: string) => [
      ...([...tela.querySelectorAll(seletor)].find((e) => e.textContent?.includes(texto))
        ?.classList ?? []),
    ],
  };
}

/** O que os testes usam para ler a tela e agir nela como a pessoa. */
function acoesNaTela(tela: HTMLElement, http: HttpTestingController, atualizar: () => void) {
  const textoDe = (elemento: Element | null | undefined) =>
    (elemento?.textContent ?? '').replace(/\s+/g, ' ').trim();

  const campo = (rotulo: string) => {
    const label = [...tela.querySelectorAll('label')].find(
      (item) => textoDe(item.querySelector('.rotulo')) === rotulo,
    );
    if (!label) {
      throw new Error(`Campo "${rotulo}" não está na tela.`);
    }
    return label;
  };

  const botao = (nome: string) =>
    [...tela.querySelectorAll('button')].find(
      (item) => (item.getAttribute('aria-label') ?? textoDe(item)) === nome,
    );

  return {
    http,
    texto: () => textoDe(tela),
    existeCampo: (rotulo: string) =>
      [...tela.querySelectorAll('.rotulo')].some((item) => textoDe(item) === rotulo),
    valor: (rotulo: string) => campo(rotulo).querySelector('input')!.value,
    escolhido: (rotulo: string) =>
      textoDe(campo(rotulo).querySelector('select')!.selectedOptions[0]),
    /** Rótulo do campo com o foco, ou o texto do elemento focado. */
    foco: () =>
      textoDe(
        document.activeElement?.closest('label')?.querySelector('.rotulo') ??
          document.activeElement,
      ),
    erro: (rotulo: string) => textoDe(campo(rotulo).querySelector('[role="alert"]')),
    aviso: () => textoDe(tela.querySelector('.aviso.erro')),
    /** Texto das células da linha, separadas por espaço; vazio se a linha não existe. */
    linha: (nome: string) => {
      const linha = [...tela.querySelectorAll('tbody tr')].find((tr) =>
        textoDe(tr.querySelector('th')).startsWith(nome),
      );
      return [...(linha?.children ?? [])].map(textoDe).join(' ');
    },
    /** Texto de todas as linhas da tabela, na ordem em que aparecem. */
    linhas: () =>
      [...tela.querySelectorAll('tbody tr')].map((linha) =>
        [...linha.children].map(textoDe).join(' | '),
      ),
    opcoes: (rotulo: string) =>
      [...campo(rotulo).querySelectorAll('option')].map((opcao) => textoDe(opcao)),
    botao,
    digitar: (rotulo: string, valor: string) => {
      const input = campo(rotulo).querySelector('input')!;
      input.value = valor;
      input.dispatchEvent(new Event('input'));
    },
    sairDoCampo: (rotulo: string) => {
      campo(rotulo).querySelector('input')!.dispatchEvent(new Event('change'));
      atualizar();
    },
    escolher: (rotulo: string, opcao: string) => {
      const select = campo(rotulo).querySelector('select')!;
      select.selectedIndex = [...select.options].findIndex((item) => textoDe(item) === opcao);
      select.dispatchEvent(new Event('change'));
      atualizar();
    },
    clicar: (nome: string) => {
      const alvo = botao(nome);
      if (!alvo || alvo.disabled) {
        throw new Error(`Botão "${nome}" não está disponível.`);
      }
      alvo.click();
      atualizar();
    },
    /** Confere método e endereço, devolve a resposta simulada e o corpo que a tela enviou. */
    responder: (metodo: string, url: string, resposta: object | null, status = 200): unknown => {
      const chamada = http.expectOne({ method: metodo, url });
      chamada.flush(resposta, { status, statusText: `HTTP ${status}` });
      atualizar();
      return chamada.request.body;
    },
  };
}

/** Respostas de erro no formato da API (D-19). */
export const erro400 = (campo: string, mensagem: string) => ({
  title: 'Dados inválidos',
  status: 400,
  detail: mensagem,
  errors: { [campo]: [mensagem] },
});
export const erro422 = (detail: string) => ({
  title: 'Regra de negócio violada',
  status: 422,
  detail,
});
export const erro404 = (detail: string) => ({
  title: 'Recurso não encontrado',
  status: 404,
  detail,
});
