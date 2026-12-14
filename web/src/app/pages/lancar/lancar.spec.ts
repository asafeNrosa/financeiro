import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';

describe('Lancar', () => {
  it('T42_Abas_CadaUmaAbreOSeuLancamento_EAPrimeiraESaida', async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
    const harness = await RouterTestingHarness.create('/lancar');
    const tela = harness.routeNativeElement!;
    const titulo = () => tela.querySelector('h2')?.textContent;
    expect(titulo()).toBe('Lançar saída');

    const titulos: (string | null | undefined)[] = [];
    for (const aba of [...tela.querySelectorAll('nav a')]) {
      await harness.navigateByUrl(aba.getAttribute('href')!);
      titulos.push(titulo());
    }
    expect(titulos).toEqual([
      'Lançar saída',
      'Lançar entrada',
      'Lançar depósito em cofrinho',
      'Lançar transferência',
    ]);
  });
});
