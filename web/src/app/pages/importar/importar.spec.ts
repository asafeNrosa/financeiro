import { RelatorioDaAba, RelatorioDaImportacao } from '../../core/importacao-api';
import { abrirTela, erro400, erro422 } from '../../testing';
import { Importar } from './importar';

const ANO = 'Ano da planilha';
const PLANILHA = 'Planilha';
const URL = '/api/importacao?ano=2031';
const CINCO_MB = 5 * 1024 * 1024;

const vazia = (aba: string): RelatorioDaAba => ({
  aba,
  lidas: 0,
  importadas: [],
  jaImportadas: [],
  divergentes: [],
  ignoradas: [],
  avisos: [],
});

/** Os totais não fecham de propósito: a tela mostra os da API, sem somar. */
const relatorio: RelatorioDaImportacao = {
  ano: 2031,
  totalLidas: 901,
  totalImportadas: 902,
  totalJaImportadas: 903,
  totalDivergentes: 904,
  totalIgnoradas: 905,
  abas: [
    vazia('DASHBOARD'),
    {
      ...vazia('ENTRADAS'),
      lidas: 2,
      importadas: [
        { linha: 4, celula: 'D4', mes: 1, descricao: 'Salário', valor: 3000 },
        { linha: 4, celula: 'F4', mes: 2, descricao: 'Salário', valor: 3000.5 },
      ],
    },
    {
      ...vazia('SAÍDAS'),
      lidas: 4,
      jaImportadas: [{ linha: 5, celula: 'D5', mes: 1, descricao: 'Água', valor: 100 }],
      divergentes: [
        {
          linha: 6,
          celula: 'H6',
          mes: 3,
          descricao: 'Aluguel',
          valorGravado: 1000,
          valorDaPlanilha: 1100,
          contaGravada: 'PIX Asafe',
          contaDaPlanilha: null,
        },
      ],
      ignoradas: [
        {
          linha: 71,
          celula: 'H71',
          mes: 3,
          descricao: 'Resgate (Usar)',
          valor: '50',
          motivo: 'Resgate não suportado.',
        },
        {
          linha: 8,
          celula: 'D8',
          mes: null,
          descricao: null,
          valor: 'abc',
          motivo: 'Descrição vazia.',
        },
      ],
      avisos: ['Linha 5: categoria "MERCADO" importada como "Alimentação".'],
    },
  ],
  avisos: ['A planilha só informa o mês: todos os lançamentos foram gravados no dia 1.'],
};

const planilha = (nome = 'financeiro.xlsx', tamanho = 10) =>
  new File([new Uint8Array(tamanho)], nome);

function abrir() {
  const tela = abrirTela(Importar);
  const campo = document.querySelector<HTMLInputElement>('input[type="file"]')!;
  // O jsdom não deixa escolher arquivo; esvaziar o campo tira o escolhido, como no navegador.
  let arquivos: File[] = [];
  Object.defineProperty(campo, 'files', { get: () => arquivos });
  Object.defineProperty(campo, 'value', { set: () => (arquivos = []) });

  return {
    ...tela,
    campo,
    anexado: () => arquivos[0]?.name,
    importar: (arquivo = planilha(), ano = '2031') => {
      arquivos = [arquivo];
      tela.digitar(ANO, ano);
      tela.clicar('Importar');
    },
    /** Títulos dos detalhes de uma aba, com "+" nos que estão abertos. */
    detalhes: () =>
      [...document.querySelectorAll('details')].map(
        (item) =>
          `${item.open ? '+' : '-'} ${item.querySelector('summary')!.textContent!.replace(/\s+/g, ' ').trim()}`,
      ),
  };
}

describe('Importar', () => {
  afterEach(() => document.body.replaceChildren());

  it('T47_AoAbrir_AvisaQueNaoHaDesfazerERecomendaBackup', () => {
    const tela = abrir();

    expect(tela.texto()).toContain('A importação não tem “desfazer”.');
    expect(tela.texto()).toContain('backup');
    expect(tela.valor(ANO)).toBe('');
  });

  it('T47_Importar_EnviaOArquivoEOAnoComoAApiEspera', () => {
    const tela = abrir();
    const arquivo = planilha('FINANCEIRO.XLSX', CINCO_MB);
    tela.importar(arquivo);

    const corpo = tela.responder('POST', URL, relatorio) as FormData;
    expect([...corpo.keys()]).toEqual(['arquivo']);
    expect((corpo.get('arquivo') as File).name).toBe('FINANCEIRO.XLSX');
    expect((corpo.get('arquivo') as File).size).toBe(CINCO_MB);
  });

  it('T47_Enviando_AvisaENaoEnviaDuasVezes', () => {
    const tela = abrir();
    tela.importar();

    expect(tela.texto()).toContain('Enviando a planilha…');
    expect(tela.botao('Importar')!.disabled).toBe(true);
    expect(tela.campo.disabled).toBe(true);
    document.querySelector('form')!.dispatchEvent(new Event('submit')); // Enter no campo

    tela.responder('POST', URL, relatorio); // falha se houver dois envios
    expect(tela.texto()).not.toContain('Enviando a planilha…');
    expect(tela.botao('Importar')!.disabled).toBe(false);
  });

  it.each([
    ['extensao', planilha('financeiro.xls'), 'Escolha um arquivo .xlsx.'],
    ['tamanho', planilha('financeiro.xlsx', CINCO_MB + 1), 'O arquivo deve ter no máximo 5 MB.'],
  ])('T47_ArquivoRecusadoNoFront_%s_NaoEEnviado', (_, arquivo, mensagem) => {
    const tela = abrir();
    tela.importar(arquivo);

    tela.http.expectNone(URL);
    expect(tela.erro(PLANILHA)).toBe(mensagem);
  });

  it('T47_AnoQueNaoENumero_NaoEEnviado', () => {
    const tela = abrir();
    tela.importar(planilha(), '20x1');

    tela.http.expectNone(() => true);
    expect(tela.erro(ANO)).toBe('Digite um número inteiro.');
    expect(tela.anexado()).toBe('financeiro.xlsx');
  });

  it('T47_SemArquivoESemAno_QuemRecusaEAApi', () => {
    const tela = abrir();
    tela.clicar('Importar');

    const recusa = {
      title: 'Dados inválidos',
      errors: {
        ano: ['Informe o ano da planilha.'],
        arquivo: ['Envie a planilha .xlsx no campo arquivo.'],
      },
    };
    const corpo = tela.responder('POST', '/api/importacao', recusa, 400) as FormData;
    expect([...corpo.keys()]).toEqual([]);
    expect(tela.erro(ANO)).toBe('Informe o ano da planilha.');
    expect(tela.erro(PLANILHA)).toBe('Envie a planilha .xlsx no campo arquivo.');
  });

  it('T47_ArquivoInvalido_MostraO400DaApiEPedeOutroArquivo', () => {
    const tela = abrir();
    tela.importar();
    const mensagem = 'A planilha não tem a(s) aba(s): COFRINHOS.';
    tela.responder('POST', URL, erro400('arquivo', mensagem), 400);

    expect(tela.erro(PLANILHA)).toBe(mensagem);
    expect(tela.anexado()).toBeUndefined();
    expect(tela.valor(ANO)).toBe('2031');
  });

  it.each([
    'Só é possível importar até o ano seguinte ao atual (2030).',
    'Outra importação gravou ao mesmo tempo. Nada desta foi gravado. Tente novamente.',
    'Há lançamentos deste ano importados por uma versão anterior, que não permite reconhecê-los.',
  ])('T47_Recusa422_MostraOTextoDaApiEMantemOArquivo: %s', (mensagem) => {
    const tela = abrir();
    tela.importar();
    tela.responder('POST', URL, erro422(mensagem), 422);

    expect(tela.aviso()).toBe(mensagem);
    expect(tela.anexado()).toBe('financeiro.xlsx');
    expect(tela.texto()).not.toContain('Relatório da importação');
  });

  it('T47_Relatorio_MostraAsContagensDaApiNoTopo', () => {
    const tela = abrir();
    tela.importar();
    tela.responder('POST', URL, relatorio);

    expect(tela.foco()).toBe('Relatório da importação de 2031');
    expect(tela.texto()).toContain('Arquivo: financeiro.xlsx');
    expect(tela.linhas().slice(0, 3)).toEqual([
      'DASHBOARD | 0 | 0 | 0 | 0 | 0',
      'ENTRADAS | 2 | 2 | 0 | 0 | 0',
      'SAÍDAS | 4 | 0 | 1 | 1 | 2',
    ]);
    const total = [...document.querySelectorAll('tfoot tr > *')].map((e) => e.textContent!.trim());
    expect(total).toEqual(['Total', '901', '902', '903', '904', '905']);
    expect(tela.texto()).toContain('todos os lançamentos foram gravados no dia 1.');
    expect(tela.anexado()).toBeUndefined();
  });

  it('T47_Relatorio_DetalhaCadaGrupoPorAba', () => {
    const tela = abrir();
    tela.importar();
    tela.responder('POST', URL, relatorio);

    expect(tela.detalhes()).toEqual([
      '- DASHBOARD',
      '- ENTRADAS',
      '- Importadas (2)',
      '+ SAÍDAS Avisos: 1',
      '+ Divergentes (1)',
      '+ Ignoradas (2)',
      '- Avisos (1)',
      '- Já importadas (1)',
    ]);
    expect(tela.linhas().slice(3)).toEqual([
      '4 | D4 | Janeiro | Salário | R$ 3.000,00',
      '4 | F4 | Fevereiro | Salário | R$ 3.000,50',
      '6 | H6 | Março | Aluguel | R$ 1.000,00 | R$ 1.100,00 | PIX Asafe | em branco',
      '71 | H71 | Março | Resgate (Usar) | 50 | Resgate não suportado.',
      '8 | D8 | — | — | abc | Descrição vazia.',
      '5 | D5 | Janeiro | Água | R$ 100,00',
    ]);
    expect(tela.texto()).toContain('Linha 5: categoria "MERCADO" importada como "Alimentação".');
    expect(tela.texto()).toContain('Nada foi alterado');
    expect(tela.texto()).not.toContain('Nada novo foi gravado');
  });

  it('T47_Reimportar_DizQueNadaNovoFoiGravado', () => {
    const tela = abrir();
    tela.importar();
    tela.responder('POST', URL, relatorio);

    tela.importar();
    expect(tela.texto()).not.toContain('Relatório da importação'); // o antigo sai ao enviar
    tela.responder('POST', URL, {
      ...relatorio,
      totalLidas: 2,
      totalImportadas: 0,
      totalJaImportadas: 1,
      totalDivergentes: 0,
      totalIgnoradas: 1,
      abas: [
        {
          ...vazia('SAÍDAS'),
          lidas: 2,
          jaImportadas: relatorio.abas[2].jaImportadas,
          ignoradas: relatorio.abas[2].ignoradas.slice(0, 1),
        },
      ],
    });

    expect(tela.texto()).toContain(
      'Nada novo foi gravado: as linhas aceitas já estavam importadas.',
    );
    expect(tela.linhas()[0]).toBe('SAÍDAS | 2 | 0 | 1 | 0 | 1');
  });
});
