import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import localePt from '@angular/common/locales/pt';
import {
  ApplicationConfig,
  DEFAULT_CURRENCY_CODE,
  LOCALE_ID,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter, withComponentInputBinding, withRouterConfig } from '@angular/router';
import { routes } from './app.routes';

registerLocaleData(localePt);

/** Dinheiro em reais e textos no formato brasileiro (C-11). Os testes usam os mesmos. */
export const formatoBrasileiro = [
  { provide: LOCALE_ID, useValue: 'pt-BR' },
  { provide: DEFAULT_CURRENCY_CODE, useValue: 'BRL' },
];

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    ...formatoBrasileiro,
    provideHttpClient(),
    provideRouter(
      routes,
      withComponentInputBinding(),
      // "Voltar" recusado durante uma gravação não pode estragar o histórico (D-64).
      withRouterConfig({ canceledNavigationResolution: 'computed' }),
    ),
  ],
};
