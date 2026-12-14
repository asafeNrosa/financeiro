import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';

describe('Cadastros', () => {
  it('T41_Abas_CadaUmaAbreOSeuCadastro_EAPrimeiraECategorias', async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
    const harness = await RouterTestingHarness.create('/cadastros');
    const tela = harness.routeNativeElement!;
    const titulo = () => tela.querySelector('h2')?.textContent;
    expect(titulo()).toBe('Categorias');

    const abas = [...tela.querySelectorAll('nav a')].map((aba) => aba.getAttribute('href')!);
    const titulos: (string | null | undefined)[] = [];
    for (const aba of abas) {
      await harness.navigateByUrl(aba);
      titulos.push(titulo());
    }
    expect(titulos).toEqual(['Categorias', 'Cofrinhos', 'Cartões', 'Saldo inicial das contas']);
  });
});
