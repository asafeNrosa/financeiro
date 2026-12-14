import { MESES } from '../../../core/periodo';
import { abrirPagina, erro404, erro422 } from '../../../testing';
import { SERIES, SERIES_ZERADAS } from '../dados-de-teste';
import { Desenhista, MESES_CURTOS, abreviarReais, configurar, encurtarRotulo } from './desenho';
import { DadosDoGrafico, montarGraficos } from './montagem';

const reais = (texto: string) => texto.replace(/\s/g, ' ');
const achar = (titulo: string, series = SERIES) =>
  montarGraficos(series).find((grafico) => grafico.titulo === titulo)!;
const nomes = (titulo: string) => achar(titulo).series.map(({ nome }) => nome);

describe('Dados dos gráficos', () => {
  it('T45_H12_SaoOs7Graficos_ComAFormaDeCadaUm', () => {
    expect(montarGraficos(SERIES).map(({ titulo, tipo }) => [titulo, tipo])).toEqual([
      ['Entradas e saídas', 'barras'],
      ['Evolução do saldo', 'linhas'],
      ['Despesas por categoria', 'empilhadas'],
      ['Gastos por responsável', 'barras'],
      ['Evolução dos cofrinhos', 'linhas'],
      ['Faturas dos cartões', 'barras'],
      ['Transferências', 'barras'],
    ]);
  });

  it('T45_C09_OsValoresSaoOsDaApi_SemConta', () => {
    const { entradasESaidas, evolucaoDoSaldo, evolucaoDosCofrinhos } = SERIES;
    const [entradas, saidas] = achar('Entradas e saídas').series;
    expect(entradas.valores).toBe(entradasESaidas.entradas);
    expect(saidas.valores).toBe(entradasESaidas.saidas);
    expect(achar('Evolução do saldo').series.map(({ valores }) => valores)).toEqual([
      evolucaoDoSaldo.disponivel,
      evolucaoDoSaldo.comprometido,
      evolucaoDoSaldo.saldoLivre,
    ]);
    expect(achar('Evolução dos cofrinhos').series[0].valores).toBe(evolucaoDosCofrinhos.reservado);
  });

  it('T45_ItensZeradosNoAno_NaoAparecem_EAsSeriesFixasSim', () => {
    expect(nomes('Despesas por categoria')).toEqual(['Alimentação', 'Casa', 'Lazer']);
    expect(nomes('Evolução dos cofrinhos')).toEqual(['Reservado (todos)', 'Carro', 'Dia a dia']);
    expect(nomes('Faturas dos cartões')).toEqual(['Crédito Ari', 'Crédito Asafe']);
    expect(nomes('Transferências')).toEqual(['Ari para Asafe', 'Asafe para Ari']);
  });

  it('T45_RN01_SemResponsavel_TemNomeProprio', () => {
    expect(nomes('Gastos por responsável')).toEqual(['Ari', 'Asafe', 'Sem responsável']);
  });

  it('T45_ACorEDoItem_EOFiltroNaoATroca', () => {
    const casa = achar('Despesas por categoria').series.find(({ nome }) => nome === 'Casa')!;
    const soCasa = achar('Despesas por categoria', {
      ...SERIES,
      despesasPorCategoria: [SERIES.despesasPorCategoria[1]],
    });

    expect(soCasa.series[0].cor).toBe(casa.cor);
  });

  it('T45_OsPrimeirosCartoes_NaoUsamACorDasPessoas', () => {
    const pessoas = achar('Gastos por responsável').series.map(({ cor }) => cor);
    const cartoes = achar('Faturas dos cartões').series.map(({ cor }) => cor);

    expect(cartoes.filter((cor) => pessoas.includes(cor))).toEqual([]);
  });

  it('T45_Ate24Categorias_NenhumaRepeteCorETextura', () => {
    const despesasPorCategoria = Array.from({ length: 24 }, (_, posicao) => ({
      categoriaId: posicao + 1,
      nome: `Categoria ${posicao + 1}`,
      valores: [1],
    }));
    const { series } = achar('Despesas por categoria', { ...SERIES, despesasPorCategoria });

    expect(new Set(series.map(({ cor, textura }) => `${cor} ${textura}`)).size).toBe(24);
  });
});

describe('Configuração do Chart.js', () => {
  const config = (titulo: string) => configurar(achar(titulo), (variavel) => variavel);
  // Os retornos das opções do Chart.js são chamados aqui só com o que usam.
  const opcoes = (titulo: string) => config(titulo).options as any;

  it('T45_Eixos_MesesEmPortugues_EReaisAbreviados', () => {
    expect(config('Entradas e saídas').data.labels).toEqual(MESES_CURTOS);
    expect(MESES_CURTOS.join(' ')).toBe('jan fev mar abr mai jun jul ago set out nov dez');
    expect(reais(abreviarReais(7500))).toBe('R$ 7,5 mil');
    expect(reais(abreviarReais(-2000))).toBe('-R$ 2 mil');
    expect(reais(abreviarReais(0))).toBe('R$ 0');
    const { y } = opcoes('Evolução do saldo').scales;
    expect(reais(y.ticks.callback(500))).toBe('R$ 500');
    expect(y.beginAtZero).toBe(true);
  });

  it('T45_Dica_MostraMesInteiro_EReaisCom2Casas', () => {
    const { callbacks } = opcoes('Evolução do saldo').plugins.tooltip;
    expect(callbacks.title([{ dataIndex: 2 }])).toBe('Março');
    expect(reais(callbacks.label({ dataset: { label: 'Saldo livre' }, raw: -2430.5 }))).toBe(
      'Saldo livre: -R$ 2.430,50',
    );
  });

  it('T45_SoAsCategoriasSaoEmpilhadas_EADicaDelasOmiteZeros', () => {
    const categorias = opcoes('Despesas por categoria');
    expect(categorias.scales.y.stacked).toBe(true);
    expect(categorias.plugins.tooltip.filter({ raw: 0 })).toBe(false);
    const entradas = opcoes('Entradas e saídas');
    expect(entradas.scales.y.stacked).toBe(false);
    expect(entradas.plugins.tooltip.filter({ raw: 0 })).toBe(true);
  });

  it.each([
    [330, 0],
    [700, 50],
  ])('T48_MesesNoEixo_ComDesenhoDe%iPx_GiramNoMaximo%iGraus', (width, esperado) => {
    const escala = { chart: { width }, options: { ticks: { maxRotation: 50 } } };
    opcoes('Entradas e saídas').scales.x.beforeCalculateLabelRotation(escala);

    expect(escala.options.ticks.maxRotation).toBe(esperado);
  });

  it('T48_NomesDoDetalhamento_SaoCortadosSoNoDesenhoEstreito', () => {
    const rotulo = ['Revisão dos 40 mil', 'Veículos'];

    expect(encurtarRotulo(rotulo, 330)).toEqual(['Revisão dos 4…', 'Veículos']);
    expect(encurtarRotulo('Mecânica carro', 330)).toBe('Mecânica carro');
    expect(encurtarRotulo(rotulo, 700)).toEqual(rotulo);
  });

  it('T45_NegativosVaoParaODesenho', () => {
    expect(config('Evolução do saldo').data.datasets[2].data[0]).toBe(-2430);
  });
});

describe('Graficos', () => {
  const desenhos: {
    dados: DadosDoGrafico;
    destroy: ReturnType<typeof vi.fn>;
    setDatasetVisibility: ReturnType<typeof vi.fn>;
    update: ReturnType<typeof vi.fn>;
  }[] = [];

  beforeEach(() => {
    desenhos.length = 0;
    // O jsdom não tem canvas: guarda o que iria para o Chart.js.
    vi.spyOn(Desenhista, 'desenhar').mockImplementation((_, dados) => {
      const desenho = {
        dados,
        destroy: vi.fn(),
        setDatasetVisibility: vi.fn(),
        update: vi.fn(),
      };
      desenhos.push(desenho);
      return desenho as unknown as ReturnType<typeof Desenhista.desenhar>;
    });
  });
  afterEach(() => vi.restoreAllMocks());

  const URL = '/api/painel/series?ano=2027';

  async function abrir(series: object = SERIES) {
    const tela = await abrirPagina('/painel?ano=2027&mes=1');
    tela.responder('GET', '/api/categorias', [{ id: 1, nome: 'Casa', ativa: true }]);
    tela.responder('GET', '/api/cartoes', [{ id: 7, nome: 'Nubank', pessoa: 1, ativo: true }]);
    tela.responder('GET', URL, series);
    await tela.esperar();
    return {
      ...tela,
      filtrar: async (rotulo: string, opcao: string) => {
        tela.escolher(rotulo, opcao);
        await tela.esperar();
      },
    };
  }

  it('T45_RF17_Os7GraficosAparecem_ComOsDadosDaApi', async () => {
    const tela = await abrir({
      ...SERIES,
      transferencias: { ...SERIES.transferencias, ariParaAsafe: [45, ...Array(11).fill(0)] },
    });

    expect(tela.texto()).toContain('Gráficos de 2027');
    expect(desenhos.map(({ dados }) => dados.titulo)).toEqual(
      montarGraficos(SERIES).map(({ titulo }) => titulo),
    );
    expect(desenhos[0].dados.series.map(({ valores }) => valores)).toEqual([
      SERIES.entradasESaidas.entradas,
      SERIES.entradasESaidas.saidas,
    ]);
    expect(tela.rotulos('canvas')[0]).toBe(
      'Entradas e saídas: gráfico de barras por mês em 2027, com Entradas, Saídas. Os valores estão em “Ver como tabela”.',
    );
  });

  it('T45_SemValores_MostraSemDadosNoPeriodo_ENaoDesenha', async () => {
    const tela = await abrir(SERIES_ZERADAS);

    expect(tela.texto().match(/Sem dados no período\./g)).toHaveLength(7);
    expect(desenhos).toEqual([]);
  });

  it('T45_VerComoTabela_TemOsMesmosValores', async () => {
    const linhas = (await abrir()).linhas();

    expect(linhas.slice(0, 2)).toEqual([
      'Janeiro | R$ 7.500,00 | R$ 2.470,00',
      'Fevereiro | R$ 8.150,00 | R$ 2.970,00',
    ]);
    expect(linhas.slice(0, 12).map((linha) => linha.split(' | ')[0])).toEqual(MESES);
    expect(linhas[12]).toBe('Janeiro | R$ 7.910,00 | R$ 5.480,00 | -R$ 2.430,00');
  });

  it.each([
    ['Responsável', 'Ari', 'ano=2027&pessoa=1'],
    ['Categoria', 'Casa', 'ano=2027&categoriaId=1'],
    ['Forma de pagamento', 'Crédito', 'ano=2027&forma=3'],
    ['Cartão', 'Nubank (Ari)', 'ano=2027&cartaoId=7'],
  ])('T45_RF16_MudarOFiltro_%s_RecarregaOsGraficos', async (rotulo, opcao, consulta) => {
    const tela = await abrir();
    await tela.filtrar(rotulo, opcao);
    expect(tela.texto()).toContain('Carregando os gráficos…');
    const antigos = desenhos.splice(0);
    expect(antigos.every(({ destroy }) => destroy.mock.calls.length === 1)).toBe(true);

    tela.responder('GET', `/api/painel/series?${consulta}`, SERIES);
    await tela.esperar();
    expect(desenhos).toHaveLength(6); // transferências está zerado
  });

  it('T45_Ano_RecarregaOsGraficos', async () => {
    const tela = await abrir();
    await tela.preencher('Ano', '2028');
    tela.responder('GET', '/api/painel/series?ano=2028', SERIES);

    expect(tela.texto()).toContain('Gráficos de 2028');
  });

  it('T45_D44_MesEPosicao_NaoMudamOsGraficos', async () => {
    const tela = await abrir();
    await tela.filtrar('Mês dos totais', 'Março');
    await tela.filtrar('Posição dos saldos', 'Início do ano');

    tela.http.expectNone((chamada) => chamada.url === '/api/painel/series');
    expect(tela.texto()).not.toContain('Carregando os gráficos…');
    expect(desenhos.some(({ destroy }) => destroy.mock.calls.length > 0)).toBe(false);
  });

  it('T45_RespostaAtrasada_NaoSobrescreveAMaisNova', async () => {
    const tela = await abrir();
    await tela.filtrar('Responsável', 'Ari');
    const antiga = tela.http.expectOne(`${URL}&pessoa=1`);
    await tela.filtrar('Responsável', 'Asafe');

    expect(antiga.cancelled).toBe(true);
    tela.responder('GET', `${URL}&pessoa=2`, SERIES);
    expect(tela.texto()).not.toContain('Carregando os gráficos…');
  });

  it('T45_Legenda_EscondeEMostraASerie_ESoExisteComMaisDeUma', async () => {
    const tela = await abrir({
      ...SERIES,
      faturasDosCartoes: [SERIES.faturasDosCartoes[0]],
    });
    expect(tela.botao('Crédito Ari')).toBeUndefined();
    expect(tela.texto()).toContain('Crédito Ari');

    tela.clicar('Entradas');
    expect(tela.botao('Entradas')!.getAttribute('aria-pressed')).toBe('false');
    expect(desenhos[0].setDatasetVisibility).toHaveBeenLastCalledWith(0, false);
    tela.clicar('Entradas');
    expect(tela.botao('Entradas')!.getAttribute('aria-pressed')).toBe('true');
    expect(desenhos[0].setDatasetVisibility).toHaveBeenLastCalledWith(0, true);
    expect(desenhos[0].update).toHaveBeenCalledTimes(2);
  });

  it('T45_SairDaTela_DestroiOsGraficos', async () => {
    const tela = await abrir();
    expect(desenhos.length).toBeGreaterThan(0);
    await tela.irPara('/');

    expect(desenhos.map(({ destroy }) => destroy.mock.calls.length)).toEqual(desenhos.map(() => 1));
  });

  it.each([
    [
      400,
      { title: 'Dados inválidos', errors: { ano: ['O ano deve estar entre 2 e 9998.'] } },
      'O ano deve estar entre 2 e 9998.',
    ],
    [404, erro404('Não encontrado.'), 'Não encontrado.'],
    [422, erro422('Regra violada.'), 'Regra violada.'],
  ])('T45_Erro%i_MostraOTextoDaApi_ETentaDeNovo', async (status, resposta, mensagem) => {
    const tela = await abrirPagina('/painel?ano=2027');
    tela.responder('GET', URL, resposta, status);
    expect(tela.aviso()).toBe(`Os gráficos não carregaram. ${mensagem}`);

    tela.clicar('Tentar de novo os gráficos');
    tela.responder('GET', URL, SERIES);
    expect(tela.aviso()).toBe('');
  });
});
