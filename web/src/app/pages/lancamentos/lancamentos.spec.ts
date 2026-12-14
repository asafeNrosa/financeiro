import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter, withComponentInputBinding } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';

describe('Lancamentos', () => {
  async function abrir(url: string) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes, withComponentInputBinding()),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    const harness = await RouterTestingHarness.create(url);
    const tela = harness.routeNativeElement!;
    const http = TestBed.inject(HttpTestingController);
    return {
      tela,
      endereco: () => TestBed.inject(Router).url,
      titulo: () => tela.querySelector('h2')?.textContent,
      pedido: (caminho: string) =>
        http.match((chamada) => chamada.url === caminho).at(-1)?.request.urlWithParams,
      clicar: async (texto: string) => {
        const link = [...tela.querySelectorAll('a')].find((a) => a.textContent!.includes(texto))!;
        link.click();
        await harness.fixture.whenStable();
      },
      trocar: async (rotulo: string, valor: string) => {
        const campo = tela.querySelector<HTMLInputElement>(`[aria-label="${rotulo}"]`)!;
        campo.value = valor;
        campo.dispatchEvent(new Event('change'));
        await harness.fixture.whenStable();
        return campo.value;
      },
    };
  }

  it('T42A_ProximoMes_TrocaOEnderecoEPedeOMesNovoAApi', async () => {
    const pagina = await abrir('/lancamentos?ano=2027&mes=12');
    expect(pagina.titulo()).toBe('Saídas de dezembro de 2027');
    expect(pagina.pedido('/api/saidas')).toBe('/api/saidas?ano=2027&mes=12');

    await pagina.clicar('Próximo mês');
    expect(pagina.endereco()).toBe('/lancamentos/saidas?ano=2028&mes=1');
    expect(pagina.titulo()).toBe('Saídas de janeiro de 2028');
    expect(pagina.pedido('/api/saidas')).toBe('/api/saidas?ano=2028&mes=1');

    await pagina.clicar('Mês anterior');
    expect(pagina.endereco()).toBe('/lancamentos/saidas?ano=2027&mes=12');
  });

  it('T42A_TrocarDeAba_MantemOMes_ECadaAbaPedeOSeuTipo', async () => {
    const pagina = await abrir('/lancamentos/saidas?ano=2027&mes=3');
    for (const [aba, caminho] of [
      ['Entradas', 'entradas'],
      ['Depósitos', 'depositos'],
      ['Transferências', 'transferencias'],
    ]) {
      await pagina.clicar(aba);
      expect(pagina.endereco()).toBe(`/lancamentos/${caminho}?ano=2027&mes=3`);
      expect(pagina.titulo()).toBe(`${aba} de março de 2027`);
      expect(pagina.pedido(`/api/${caminho}`)).toBe(`/api/${caminho}?ano=2027&mes=3`);
    }
  });

  it('T42A_EscolherMesEAno_NaMesmaAba_EAnoInvalidoVoltaAoQueEstava', async () => {
    const pagina = await abrir('/lancamentos/entradas?ano=2027&mes=3');
    await pagina.trocar('Mês', '8');
    await pagina.trocar('Ano', '2030');
    expect(pagina.endereco()).toBe('/lancamentos/entradas?ano=2030&mes=8');

    expect(await pagina.trocar('Ano', 'abc')).toBe('2030');
    expect(pagina.endereco()).toBe('/lancamentos/entradas?ano=2030&mes=8');
  });
});
