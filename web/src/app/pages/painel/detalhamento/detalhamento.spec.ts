import { escreverPercentual } from '../../../core/numeros';
import { ItemDoDetalhamento } from '../../../core/painel-api';
import { abrirPagina, erro400, erro404, erro422 } from '../../../testing';
import { Desenhista, configurarItens } from '../graficos/desenho';

const reais = (texto: string) => texto.replace(/\s/g, ' ');

const item = (
  descricao: string,
  valor: number,
  percentual: number,
  categoriaId = 2,
  categoria = 'Veículos',
): ItemDoDetalhamento => ({
  descricao,
  categoriaId,
  categoria,
  valor,
  percentual,
  itensAgrupados: null,
});

// Percentuais que não fecham com os valores: se a tela os calculasse, o teste falharia.
const MECANICA = item('Mecânica carro', 788.5, 1);
const REFORMA_CASA = item('Reforma', 600, 0.4, 1, 'Casa');
const REFORMA_VEICULOS = item('Reforma', 90.1, 0.12345);
const DEMAIS: ItemDoDetalhamento = {
  descricao: 'Demais itens',
  categoriaId: null,
  categoria: null,
  valor: 900,
  percentual: 0.3,
  itensAgrupados: 2,
};
const ITENS = [REFORMA_CASA, REFORMA_VEICULOS, DEMAIS];

const URL = '/api/painel/detalhamento?ano=2027&mes=1';

describe('Configuração do gráfico do detalhamento', () => {
  const config = (itens = ITENS, comCategoria = true) =>
    configurarItens(itens, comCategoria, (variavel) => variavel);
  // Os retornos das opções do Chart.js são chamados aqui só com o que usam.
  const opcoes = () => config().options as any;

  it('T46_BarrasHorizontais_NaOrdemEComOsValoresDaApi', () => {
    expect(opcoes().indexAxis).toBe('y');
    expect(config().data.datasets[0].data).toEqual([600, 90.1, 900]);
    expect(opcoes().scales.x.beginAtZero).toBe(true);
    expect(reais(opcoes().scales.x.ticks.callback(7500))).toBe('R$ 7,5 mil');
    expect(opcoes().scales.y.ticks.autoSkip).toBe(false);
  });

  it('T46_RN15_SemCategoriaFiltrada_ONomeLevaACategoria', () => {
    expect(config().data.labels).toEqual([
      ['Reforma', 'Casa'],
      ['Reforma', 'Veículos'],
      ['Demais itens', '2 itens somados'],
    ]);
    expect(config([MECANICA], false).data.labels).toEqual(['Mecânica carro']);
  });

  it('T46_NomeLongo_ECortadoNoEixo_EInteiroNaDica', () => {
    const nome = 'Revisão dos 40 mil quilômetros';
    const { data, options } = config([item(nome, 1, 1)], false);

    expect(data.labels).toEqual(['Revisão dos 40 mil quil…']);
    expect((options as any).plugins.tooltip.callbacks.title([{ dataIndex: 0 }])).toBe(nome);
  });

  it('T46_Dica_MostraCategoria_ValorCom2Casas_EPercentual', () => {
    const { label } = opcoes().plugins.tooltip.callbacks;

    expect(label({ dataIndex: 1 }).map(reais)).toEqual(['Veículos', 'R$ 90,10 (12,35%)']);
    expect(label({ dataIndex: 2 }).map(reais)).toEqual(['2 itens somados', 'R$ 900,00 (30,00%)']);
  });

  it('T46_DemaisItens_TemCorNeutra', () => {
    expect(config().data.datasets[0].backgroundColor).toEqual([
      '--serie-1',
      '--serie-1',
      '--serie-neutra',
    ]);
  });

  it.each([
    [1, '100,00%'],
    [0.25, '25,00%'],
    [0.0232558139534, '2,33%'],
    [0, '0,00%'],
  ])('T46_EscreverPercentual_%s', (fracao, esperado) => {
    expect(escreverPercentual(fracao)).toBe(esperado);
  });
});

describe('Detalhamento', () => {
  const desenhos: {
    itens: readonly ItemDoDetalhamento[];
    comCategoria: boolean;
    destroy: ReturnType<typeof vi.fn>;
  }[] = [];

  beforeEach(() => {
    desenhos.length = 0;
    // O jsdom não tem canvas: guarda o que iria para o Chart.js.
    vi.spyOn(Desenhista, 'desenharItens').mockImplementation((_, itens, comCategoria) => {
      const desenho = { itens, comCategoria, destroy: vi.fn() };
      desenhos.push(desenho);
      return desenho as unknown as ReturnType<typeof Desenhista.desenharItens>;
    });
  });
  afterEach(() => vi.restoreAllMocks());

  async function abrir(itens: ItemDoDetalhamento[] = ITENS, consulta = 'ano=2027&mes=1') {
    const tela = await abrirPagina(`/painel?${consulta}`);
    tela.responder('GET', '/api/categorias', [{ id: 2, nome: 'Veículos', ativa: true }]);
    tela.responder('GET', '/api/cartoes', [{ id: 7, nome: 'Nubank', pessoa: 1, ativo: true }]);
    tela.responder('GET', `/api/painel/detalhamento?${consulta}`, itens);
    await tela.esperar();
    return {
      ...tela,
      filtrar: async (rotulo: string, opcao: string) => {
        tela.escolher(rotulo, opcao);
        await tela.esperar();
      },
    };
  }

  it('CA09_T46_FiltrarVeiculosEmJaneiro_MostraMecanicaCarroDe788e50', async () => {
    const tela = await abrir();
    await tela.filtrar('Categoria', 'Veículos');
    tela.responder('GET', `${URL}&categoriaId=2`, [MECANICA]);
    await tela.esperar();

    expect(tela.texto()).toContain('Detalhamento por item de janeiro de 2027');
    expect(tela.linhas()).toEqual(['Mecânica carro | Veículos | R$ 788,50 | 100,00%']);
    expect(desenhos.at(-1)).toMatchObject({ itens: [MECANICA], comCategoria: false });
  });

  it('T46_C09_TabelaEGrafico_MostramOsItensComoAApiDevolve', async () => {
    const tela = await abrir();

    expect(tela.linhas()).toEqual([
      'Reforma | Casa | R$ 600,00 | 40,00%',
      'Reforma | Veículos | R$ 90,10 | 12,35%',
      'Demais itens 2 itens somados | — | R$ 900,00 | 30,00%',
    ]);
    expect(desenhos).toHaveLength(1);
    expect(desenhos[0]).toMatchObject({ itens: ITENS, comCategoria: true });
    expect(tela.rotulos('canvas')).toEqual([
      'Detalhamento por item: gráfico de barras horizontais de janeiro de 2027. Os mesmos itens e valores estão na tabela a seguir.',
    ]);
  });

  it('T46_RN15_Ajuda_ExplicaOCorteEm14_SoSemCategoria', async () => {
    const tela = await abrir();
    const corte =
      'Com mais de 14 itens, aparecem os 14 maiores, e os outros são somados em “Demais itens”.';
    const todos = 'Com a categoria filtrada, todos os itens aparecem, sem “Demais itens”.';
    expect(tela.texto()).toContain(corte);
    expect(tela.texto()).not.toContain(todos);

    await tela.filtrar('Categoria', 'Veículos');
    expect(tela.texto()).toContain(todos);
    expect(tela.texto()).not.toContain(corte);
  });

  it('T46_RN15_ComCategoria_MostraTodosOsItens_SemCortarNaTela', async () => {
    const itens = Array.from({ length: 16 }, (_, posicao) => item(`Item ${posicao}`, 1, 0.0625));
    const tela = await abrir(itens, 'ano=2027&mes=1&categoriaId=2');

    expect(tela.linhas()).toHaveLength(16);
    expect(desenhos[0].itens).toHaveLength(16);
  });

  it.each([
    ['Mês dos totais', 'Março', 'ano=2027&mes=3'],
    ['Mês dos totais', 'Ano inteiro', 'ano=2027'],
    ['Responsável', 'Ari', 'ano=2027&mes=1&pessoa=1'],
    ['Categoria', 'Veículos', 'ano=2027&mes=1&categoriaId=2'],
    ['Forma de pagamento', 'Crédito', 'ano=2027&mes=1&forma=3'],
    ['Cartão', 'Nubank (Ari)', 'ano=2027&mes=1&cartaoId=7'],
  ])('T46_RF16_MudarOFiltro_%s_%s_RecarregaOsItens', async (rotulo, opcao, consulta) => {
    const tela = await abrir();
    await tela.filtrar(rotulo, opcao);
    expect(tela.texto()).toContain('Carregando o detalhamento…');
    expect(tela.linhas()).toEqual([]);
    expect(desenhos[0].destroy).toHaveBeenCalledTimes(1);

    tela.responder('GET', `/api/painel/detalhamento?${consulta}`, [MECANICA]);
    await tela.esperar();
    expect(tela.texto()).not.toContain('Carregando o detalhamento…');
    expect(tela.linhas()).toHaveLength(1);
    expect(desenhos).toHaveLength(2);
  });

  it('T46_Ano_RecarregaOsItens', async () => {
    const tela = await abrir();
    await tela.preencher('Ano', '2028');
    tela.responder('GET', '/api/painel/detalhamento?ano=2028&mes=1', [MECANICA]);

    expect(tela.texto()).toContain('Detalhamento por item de janeiro de 2028');
    expect(tela.linhas()).toHaveLength(1);
  });

  it('T46_D45_Posicao_NaoMudaOsItens', async () => {
    const tela = await abrir();
    await tela.filtrar('Posição dos saldos', 'Início do ano');

    tela.http.expectNone((chamada) => chamada.url === '/api/painel/detalhamento');
    expect(tela.linhas()).toHaveLength(3);
    expect(desenhos[0].destroy).not.toHaveBeenCalled();
  });

  it('T46_RespostaAtrasada_NaoSobrescreveAMaisNova', async () => {
    const tela = await abrir();
    await tela.filtrar('Responsável', 'Ari');
    const antiga = tela.http.expectOne(`${URL}&pessoa=1`);
    await tela.filtrar('Responsável', 'Asafe');

    expect(antiga.cancelled).toBe(true);
    tela.responder('GET', `${URL}&pessoa=2`, [MECANICA]);
    expect(tela.linhas()).toEqual(['Mecânica carro | Veículos | R$ 788,50 | 100,00%']);
  });

  it.each([
    ['ano=2027&mes=1', 'Sem itens no mês.'],
    ['ano=2027', 'Sem itens no ano.'],
  ])('T46_B08_ListaVazia_%s_MostraOAviso_ENaoDesenha', async (consulta, aviso) => {
    const tela = await abrir([], consulta);

    expect(tela.texto()).toContain(aviso);
    expect(tela.linhas()).toEqual([]);
    expect(desenhos).toEqual([]);
  });

  it('T46_SairDaTela_DestroiOGrafico', async () => {
    const tela = await abrir();
    await tela.irPara('/');

    expect(desenhos.map(({ destroy }) => destroy.mock.calls.length)).toEqual([1]);
  });

  it.each([
    [400, erro400('ano', 'O ano deve estar entre 2 e 9998.'), 'O ano deve estar entre 2 e 9998.'],
    [404, erro404('Não encontrado.'), 'Não encontrado.'],
    [422, erro422('Regra violada.'), 'Regra violada.'],
    [500, null, 'O servidor não respondeu como esperado. Tente de novo em instantes.'],
  ])('T46_Erro%i_MostraOTexto_ETentaDeNovo', async (status, resposta, mensagem) => {
    const tela = await abrirPagina('/painel?ano=2027&mes=1');
    tela.responder('GET', URL, resposta, status);
    expect(tela.aviso()).toBe(`O detalhamento não carregou. ${mensagem}`);

    tela.clicar('Tentar de novo o detalhamento');
    expect(tela.aviso()).toBe('');
    tela.responder('GET', URL, [MECANICA]);
    expect(tela.linhas()).toHaveLength(1);
  });
});
