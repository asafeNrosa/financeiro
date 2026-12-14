import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Inicio } from './inicio';

describe('Inicio', () => {
  let fixture: ComponentFixture<Inicio>;
  let http: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Inicio);
    await fixture.whenStable();
  });

  afterEach(() => http.verify());

  const situacao = () => fixture.nativeElement.querySelector('[role="status"]').textContent.trim();
  const botao = () => fixture.nativeElement.querySelector('button') as HTMLButtonElement | null;

  it('T40_ServidorResponde_MostraNoAr', async () => {
    expect(situacao()).toBe('Consultando o servidor…');

    http.expectOne('/api/saude').flush({ status: 'ok' });
    await fixture.whenStable();

    expect(situacao()).toBe('Servidor no ar.');
    expect(botao()).toBeNull();
  });

  it('T40_ServidorForaDoAr_AvisaEDeixaTentarDeNovo', async () => {
    http.expectOne('/api/saude').flush('', { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();
    expect(situacao()).toContain('O servidor não respondeu.');

    botao()!.click();
    http.expectOne('/api/saude').flush({ status: 'ok' });
    await fixture.whenStable();

    expect(situacao()).toBe('Servidor no ar.');
  });
});
