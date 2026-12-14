import { hoje } from '../../core/datas';
import { abrirPagina, erro404, erro422 } from '../../testing';
import { SERIES_ZERADAS } from './dados-de-teste';

// Valores que não fecham entre si: se a tela somasse ou deduzisse algum, o teste falharia.
const VALORES = {
  disponivel: 7910,
  reservado: 500.5,
  comprometido: 5480,
  patrimonio: 1,
  saldoLivre: -3570.1,
  entradas: 7500,
  saidas: 2470,
};
const CATEGORIAS = [
  { id: 2, nome: 'Veículos', ativa: true },
  { id: 20, nome: 'Antiga', ativa: false },
  { id: 21, nome: 'Outra antiga', ativa: false },
];
const CARTOES = [
  { id: 7, nome: 'Nubank', pessoa: 1, diaFechamento: 10, diaVencimento: 17, ativo: true },
  { id: 9, nome: 'Velho', pessoa: 2, diaFechamento: null, diaVencimento: null, ativo: false },
];
const JANEIRO = 'ano=2027&mes=1';

describe('Painel', () => {
  async function abrir(consulta = JANEIRO, valores: object = VALORES) {
    const tela = await abrirPagina(`/painel?${consulta}`);
    tela.responder('GET', '/api/categorias', CATEGORIAS);
    tela.responder('GET', '/api/cartoes', CARTOES);
    tela.responder('GET', `/api/painel?${consulta}`, valores);
    return {
      ...tela,
      valores: () =>
        tela.partes('.indicador').map((partes) => partes.split(' | ').slice(0, 2).join(': ')),
      filtrar: async (rotulo: string, opcao: string) => {
        tela.escolher(rotulo, opcao);
        await tela.esperar();
      },
    };
  }

  it('T44_RF15_MostraOs7Valores_ComoAApiDevolve', async () => {
    const tela = await abrir();

    expect(tela.valores()).toEqual([
      'Disponível: R$ 7.910,00',
      'Reservado: R$ 500,50',
      'Comprometido: R$ 5.480,00',
      'Patrimônio: R$ 1,00',
      'Saldo livre: -R$ 3.570,10',
      'Total de entradas: R$ 7.500,00',
      'Total de saídas: R$ 2.470,00',
    ]);
    expect(tela.classes('.valor', '3.570,10')).toContain('erro');
    expect(tela.classes('.valor', '7.910,00')).not.toContain('erro');
    expect(tela.texto()).toContain('Por competência: a compra no crédito conta no mês da compra.');
  });

  it.each([
    ['Mês dos totais', 'Março', 'ano=2027&mes=3'],
    ['Mês dos totais', 'Ano inteiro', 'ano=2027'],
    ['Posição dos saldos', 'Início do ano', `${JANEIRO}&posicao=inicio`],
    ['Posição dos saldos', 'Fim de dezembro', `${JANEIRO}&posicao=12`],
    ['Responsável', 'Asafe', `${JANEIRO}&pessoa=2`],
    ['Categoria', 'Veículos', `${JANEIRO}&categoriaId=2`],
    ['Forma de pagamento', 'Boleto / Débito automático', `${JANEIRO}&forma=7`],
    ['Cartão', 'Nubank (Ari)', `${JANEIRO}&cartaoId=7`],
  ])('T44_RF16_MudarOFiltro_%s_%s_RecarregaOs7Valores', async (rotulo, opcao, consulta) => {
    const tela = await abrir();
    await tela.filtrar(rotulo, opcao);

    expect(tela.endereco()).toBe(`/painel?${consulta}`);
    expect(tela.escolhido(rotulo)).toBe(opcao);
    expect(tela.texto()).toContain('Carregando…');
    expect(tela.texto()).not.toContain('R$ 7.910,00');
    const novos = {
      disponivel: 1,
      reservado: 2,
      comprometido: 3,
      patrimonio: 4,
      saldoLivre: 5,
      entradas: 6,
      saidas: 7,
    };
    tela.responder('GET', `/api/painel?${consulta}`, novos);
    expect(tela.valores().map((texto) => texto.split(': ')[1])).toEqual(
      [1, 2, 3, 4, 5, 6, 7].map((valor) => `R$ ${valor},00`),
    );
    expect(tela.texto()).not.toContain('Carregando…');
  });

  it('T44_FiltrosDoEndereco_ValemJuntos_EVoltarParaTodosTiraOFiltro', async () => {
    const tela = await abrir(`${JANEIRO}&posicao=3&pessoa=1&categoriaId=2&forma=3&cartaoId=7`);
    expect(tela.escolhido('Mês dos totais')).toBe('Janeiro');
    expect(tela.escolhido('Posição dos saldos')).toBe('Fim de março');
    expect(tela.escolhido('Responsável')).toBe('Ari');
    expect(tela.escolhido('Categoria')).toBe('Veículos');
    expect(tela.escolhido('Forma de pagamento')).toBe('Crédito');
    expect(tela.escolhido('Cartão')).toBe('Nubank (Ari)');

    await tela.filtrar('Categoria', 'Todas');
    expect(tela.endereco()).toBe(`/painel?${JANEIRO}&posicao=3&pessoa=1&forma=3&cartaoId=7`);
  });

  it('T44_RespostaAtrasada_NaoSobrescreveAConsultaMaisNova', async () => {
    const tela = await abrir();
    await tela.filtrar('Responsável', 'Ari');
    const antiga = tela.http.expectOne(`/api/painel?${JANEIRO}&pessoa=1`);
    await tela.filtrar('Responsável', 'Asafe');
    expect(antiga.cancelled).toBe(true);

    tela.responder('GET', `/api/painel?${JANEIRO}&pessoa=2`, { ...VALORES, disponivel: 42 });
    expect(tela.valores()[0]).toBe('Disponível: R$ 42,00');
  });

  it('T44_Ano_MudaOsValores_EAnoInvalidoVoltaAoQueEstava', async () => {
    const tela = await abrir();
    tela.responder('GET', '/api/painel/series?ano=2027', SERIES_ZERADAS);
    tela.responder('GET', '/api/painel/detalhamento?ano=2027&mes=1', []);
    await tela.preencher('Ano', '2030');
    expect(tela.endereco()).toBe('/painel?ano=2030&mes=1');
    tela.responder('GET', '/api/painel?ano=2030&mes=1', VALORES);
    tela.responder('GET', '/api/painel/series?ano=2030', SERIES_ZERADAS);
    tela.responder('GET', '/api/painel/detalhamento?ano=2030&mes=1', []);

    await tela.preencher('Ano', 'abc');
    expect(tela.valor('Ano')).toBe('2030');
    expect(tela.http.match(() => true)).toEqual([]);
  });

  it('T44_SemAnoNoEndereco_AbreNoMesDeHoje', async () => {
    const [, mes, ano] = hoje().split('/').map(Number);
    const tela = await abrirPagina('/painel');

    tela.responder('GET', `/api/painel?ano=${ano}&mes=${mes}`, VALORES);
    expect(tela.texto()).toContain('R$ 7.910,00');
  });

  it('T44_ValorQueNaoExisteNoEndereco_EIgnorado', async () => {
    const tela = await abrirPagina(
      '/painel?ano=2027&mes=13&posicao=fim&pessoa=3&categoriaId=x&forma=99&cartaoId=-1',
    );

    tela.responder('GET', '/api/painel?ano=2027', VALORES);
    expect(tela.texto()).toContain('R$ 7.910,00');
  });

  it.each([
    [JANEIRO, 'Saldos no fim de janeiro de 2027', 'Totais de janeiro de 2027'],
    ['ano=2027', 'Saldos no fim de dezembro de 2027', 'Totais de 2027'],
    [`${JANEIRO}&posicao=inicio`, 'Saldos no início de 2027', 'Totais de janeiro de 2027'],
    ['ano=2027&posicao=4', 'Saldos no fim de abril de 2027', 'Totais de 2027'],
  ])('T44_D42_Titulos_DizemAPosicaoEOPeriodo_%s', async (consulta, saldos, totais) => {
    const tela = await abrir(consulta);

    expect(tela.texto()).toContain(saldos);
    expect(tela.texto()).toContain(totais);
  });

  it('T44_RN01_FormaSemDono_SoEOferecidaEmAmbos_EAEscolhidaContinuaVisivel', async () => {
    const tela = await abrir();
    const semDono = ['Dinheiro', 'Boleto / Débito automático', 'A definir'];
    expect(tela.opcoes('Forma de pagamento')).toEqual(expect.arrayContaining(semDono));

    await tela.filtrar('Forma de pagamento', 'Dinheiro');
    await tela.filtrar('Responsável', 'Ari');
    expect(tela.endereco()).toBe(`/painel?${JANEIRO}&pessoa=1&forma=6`);
    expect(tela.escolhido('Forma de pagamento')).toBe('Dinheiro');
    expect(tela.opcoes('Forma de pagamento')).not.toContain('A definir');

    await tela.filtrar('Forma de pagamento', 'Todas');
    expect(tela.opcoes('Forma de pagamento').filter((nome) => semDono.includes(nome))).toEqual([]);
  });

  it('T44_B05_Categorias_SoAsAtivas', async () => {
    expect((await abrir()).opcoes('Categoria')).toEqual(['Todas', 'Veículos']);
  });

  it('T44_FiltroQueSaiuDaLista_ContinuaVisivel', async () => {
    const tela = await abrir(`${JANEIRO}&categoriaId=20&cartaoId=99`);

    expect(tela.opcoes('Categoria')).toEqual(['Todas', 'Veículos', 'Antiga · desativada']);
    expect(tela.escolhido('Categoria')).toBe('Antiga · desativada');
    expect(tela.opcoes('Cartão')).toContain('Velho (Asafe) · desativado');
    expect(tela.escolhido('Cartão')).toBe('Não encontrado');
  });

  it('T44_RN16_Ajuda_DizOQueCadaFiltroMuda', async () => {
    const texto = (await abrir()).texto();

    expect(texto).toContain(
      'Categoria, forma e cartão mudam só o Comprometido, o Saldo livre e o Total de saídas.',
    );
    expect(texto).toContain('Responsável muda todos os valores.');
    expect(texto).toContain('só aparecem em “Ambos”');
  });

  it('T44_Erro400_MostraOTextoDeCadaCampo_ETentarDeNovoConsulta', async () => {
    const tela = await abrirPagina('/painel?ano=9999');
    const recusa = {
      title: 'Dados inválidos',
      status: 400,
      detail: 'Um ou mais campos têm erro.',
      errors: { ano: ['O ano deve estar entre 2 e 9998.'] },
    };
    tela.responder('GET', '/api/painel?ano=9999', recusa, 400);
    expect(tela.aviso()).toBe('O ano deve estar entre 2 e 9998.');
    expect(tela.partes('.indicador')).toEqual([]);

    tela.responder('GET', '/api/categorias', CATEGORIAS);
    tela.clicar('Tentar de novo');
    tela.responder('GET', '/api/painel?ano=9999', VALORES);
    expect(tela.aviso()).toBe('');
    expect(tela.texto()).toContain('R$ 7.910,00');
  });

  it.each([
    [404, erro404('Não encontrado.'), 'Não encontrado.'],
    [422, erro422('Regra violada.'), 'Regra violada.'],
    [500, null, 'O servidor não respondeu como esperado. Tente de novo em instantes.'],
  ])('T44_Erro%i_MostraAMensagem', async (status, resposta, mensagem) => {
    const tela = await abrirPagina(`/painel?${JANEIRO}`);
    tela.responder('GET', `/api/painel?${JANEIRO}`, resposta, status);

    expect(tela.aviso()).toBe(mensagem);
  });

  it('T44_FalhaNosCadastros_NaoImpedeOsIndicadores', async () => {
    const tela = await abrirPagina(`/painel?${JANEIRO}`);
    tela.responder('GET', '/api/cartoes', CARTOES);
    tela.responder('GET', '/api/categorias', null, 500);
    tela.responder('GET', `/api/painel?${JANEIRO}`, VALORES);
    expect(tela.texto()).toContain('R$ 7.910,00');
    expect(tela.texto()).toContain('Categorias e cartões não carregaram.');

    tela.clicar('Tentar de novo as categorias e os cartões');
    tela.responder('GET', '/api/categorias', CATEGORIAS);
    tela.responder('GET', '/api/cartoes', CARTOES);
    expect(tela.opcoes('Categoria')).toContain('Veículos');
  });

  it('T48_Filtros_ComecamRecolhidos_EMudarUmDelesNaoFecha', async () => {
    const tela = await abrir();
    const situacao = () => [
      tela.botao('Filtros')!.getAttribute('aria-expanded'),
      tela.classes('.campos', 'Ano').includes('abertos'),
    ];
    expect(situacao()).toEqual(['false', false]);

    tela.clicar('Filtros');
    await tela.filtrar('Responsável', 'Ari');
    expect(situacao()).toEqual(['true', true]);
    tela.clicar('Filtros');
    expect(situacao()).toEqual(['false', false]);
  });

  it.each([
    [JANEIRO, 'Janeiro de 2027'],
    ['ano=2027&posicao=inicio', 'Ano inteiro de 2027 · Posição: início do ano'],
    [
      `${JANEIRO}&posicao=3&pessoa=1&categoriaId=2&forma=3&cartaoId=7`,
      'Janeiro de 2027 · Posição: fim de março · Responsável: Ari · Categoria: Veículos · Forma: Crédito · Cartão: Nubank (Ari)',
    ],
  ])('T48_ResumoDosFiltros_SoTrazOsAtivos_%s', async (consulta, esperado) => {
    await abrir(consulta);

    expect(document.querySelector('.resumo')!.textContent).toBe(esperado);
  });
});
