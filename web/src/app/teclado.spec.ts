import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Cartoes } from './pages/cadastros/cartoes/cartoes';
import { Cofrinhos } from './pages/cadastros/cofrinhos/cofrinhos';
import { Importar } from './pages/importar/importar';
import { LancarDeposito } from './pages/lancar/deposito/lancar-deposito';
import { LancarEntrada } from './pages/lancar/entrada/lancar-entrada';
import { LancarSaida } from './pages/lancar/saida/lancar-saida';
import { LancarTransferencia } from './pages/lancar/transferencia/lancar-transferencia';
import { VirarAno } from './pages/virar-ano/virar-ano';
import { abrirTela } from './testing';

/** O teclado que o celular abre em cada campo digitado (seção 8 da spec, D-64). */
describe('Teclado do celular', () => {
  afterEach(() => document.body.replaceChildren());

  function abrir(componente: Type<unknown>) {
    const tela = abrirTela(componente);
    tela.http.match(() => true).forEach((chamada) => chamada.flush([]));
    TestBed.tick();
    return tela;
  }
  const teclados = () =>
    Object.fromEntries(
      [...document.querySelectorAll('label')].flatMap((campo) => {
        const input = campo.querySelector('input:not([type="file"])');
        return input
          ? [[campo.querySelector('.rotulo')!.textContent, input.getAttribute('inputmode')]]
          : [];
      }),
    );

  it.each<[string, Type<unknown>, Record<string, string | null>]>([
    ['Saida', LancarSaida, { 'Valor (R$)': 'decimal', Descrição: null, Data: 'numeric' }],
    [
      'Entrada',
      LancarEntrada,
      { 'Valor (R$)': 'decimal', 'Descrição (opcional)': null, Data: 'numeric' },
    ],
    ['Deposito', LancarDeposito, { 'Valor (R$)': 'decimal', Data: 'numeric' }],
    [
      'Transferencia',
      LancarTransferencia,
      { 'Valor (R$)': 'decimal', Descrição: null, Data: 'numeric' },
    ],
    ['VirarAno', VirarAno, { 'Ano de destino': 'numeric' }],
    ['Importar', Importar, { 'Ano da planilha': 'numeric' }],
  ])('T48_Teclado_%s_DecimalNoValor_ENumericoNaData', (_, componente, esperado) => {
    abrir(componente);

    expect(teclados()).toEqual(esperado);
  });

  it('T48_Teclado_SaidaParceladaERecorrente', () => {
    const tela = abrir(LancarSaida);
    tela.escolher('Repetição', 'Parcelada');
    expect(teclados()).toMatchObject({ 'Número de parcelas': 'numeric', Vencimento: 'numeric' });

    tela.escolher('Repetição', 'Recorrente (todo mês)');
    expect(teclados()).toMatchObject({ 'Último mês (opcional)': 'numeric' });
  });

  it('T48_Teclado_Cadastros', () => {
    abrir(Cartoes).clicar('Novo cartão');
    expect(teclados()).toEqual({
      Nome: null,
      'Dia de fechamento': 'numeric',
      'Dia de vencimento': 'numeric',
    });
    document.body.replaceChildren();
    TestBed.resetTestingModule();

    abrir(Cofrinhos).clicar('Novo cofrinho');
    expect(teclados()).toMatchObject({ 'Saldo inicial (R$)': 'decimal', 'Meta (R$)': 'decimal' });
  });
});
