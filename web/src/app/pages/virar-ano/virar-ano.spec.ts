import { abrirTela, erro400, erro422 } from '../../testing';
import { VirarAno } from './virar-ano';

const ANO = 'Ano de destino';
const URL = '/api/anos/2031/virar';
const virada = {
  ano: 2031,
  totalDeSaidas: 15,
  series: [
    {
      serieId: 4,
      descricao: 'Internet',
      saidasCriadas: 12,
      primeiraData: '2031-01-10',
      ultimaData: '2031-12-10',
    },
    {
      serieId: 9,
      descricao: 'Academia',
      saidasCriadas: 3,
      primeiraData: '2031-01-05',
      ultimaData: '2031-03-05',
    },
  ],
};

function abrirEPedir(ano: string) {
  const tela = abrirTela(VirarAno);
  tela.digitar(ANO, ano);
  tela.clicar('Virar o ano');
  return tela;
}

describe('VirarAno', () => {
  it('T47_AoAbrir_ExplicaAAcaoENaoSugereAno', () => {
    const tela = abrirTela(VirarAno);

    expect(tela.valor(ANO)).toBe('');
    expect(tela.texto()).toContain('As contas recorrentes ativas ganham saídas até dezembro');
    expect(tela.texto()).toContain('Os saldos não são gravados: são sempre calculados');
    expect(tela.texto()).toContain('continuam como estão');
  });

  it('T47_VirarOAno_SoChamaAApiDepoisDeConfirmar', () => {
    const tela = abrirEPedir('2031');

    tela.http.expectNone(URL);
    expect(tela.texto()).toContain('Virar para 2031?');
    expect(tela.botao('Virar o ano')).toBeUndefined();

    tela.clicar('Confirmar');
    tela.responder('POST', URL, virada);
  });

  it('T47_CancelarAConfirmacao_NaoChamaAApi', () => {
    const tela = abrirEPedir('2031');
    tela.clicar('Cancelar');

    tela.http.expectNone(URL);
    expect(tela.texto()).not.toContain('Virar para 2031?');
    expect(tela.valor(ANO)).toBe('2031');
  });

  it('T47_Virada_MostraOQueAApiCriou', () => {
    const tela = abrirEPedir('2031');
    tela.clicar('Confirmar');
    expect(tela.texto()).toContain('Virando o ano…');
    expect(tela.botao('Confirmar')!.disabled).toBe(true);
    tela.responder('POST', URL, virada);

    expect(tela.foco()).toBe('Virada para 2031');
    expect(tela.texto()).toContain('Saídas criadas: 15.');
    expect(tela.linhas()).toEqual([
      'Internet | 12 | 10/01/2031 | 10/12/2031',
      'Academia | 3 | 05/01/2031 | 05/03/2031',
    ]);
  });

  it('T47_ViradaRepetida_DizQueNadaFoiDuplicado', () => {
    const tela = abrirEPedir('2031');
    tela.clicar('Confirmar');
    tela.responder('POST', URL, virada);

    tela.clicar('Virar o ano');
    expect(tela.texto()).not.toContain('Virada para 2031');
    tela.clicar('Confirmar');
    tela.responder('POST', URL, { ano: 2031, totalDeSaidas: 0, series: [] });

    expect(tela.texto()).toContain('Nenhuma saída foi criada, e nada foi duplicado');
    expect(tela.linhas()).toEqual([]);
  });

  it.each([
    ['400', erro400('ano', 'O ano deve estar entre 2 e 9998.')],
    ['422', erro422('Só é possível virar para um ano depois do ano inicial (2031).')],
  ])('T47_Recusa%s_MostraOTextoDaApi', (status, recusa) => {
    const tela = abrirEPedir('2031');
    tela.clicar('Confirmar');
    tela.responder('POST', URL, recusa, Number(status));

    expect(tela.aviso()).toBe(recusa.detail);
    expect(tela.texto()).not.toContain('Virada para 2031');
    tela.clicar('Fechar');
    expect(tela.botao('Virar o ano')).toBeDefined();
  });

  it('T47_AnoZero_TambemVaiParaAApi', () => {
    const tela = abrirEPedir('0');
    tela.clicar('Confirmar');
    const recusa = erro400('ano', 'O ano deve estar entre 2 e 9998.');
    tela.responder('POST', '/api/anos/0/virar', recusa, 400);

    expect(tela.aviso()).toBe('O ano deve estar entre 2 e 9998.');
  });

  it.each([
    ['', 'Informe o ano de destino.'],
    ['abc', 'Digite um número inteiro.'],
  ])('T47_AnoQueNaoCabeNoEndereco_%s_NaoPedeConfirmacao', (digitado, mensagem) => {
    const tela = abrirEPedir(digitado);

    expect(tela.erro(ANO)).toBe(mensagem);
    expect(tela.botao('Confirmar')).toBeUndefined();
  });
});
