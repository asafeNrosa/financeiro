import { CARTOES, CATEGORIAS } from '../pages/contas/dados-de-teste';
import { abrirPagina, erro422 } from '../testing';

const AGUARDE = 'Aguarde: a gravação ainda não terminou.';
type Pagina = Awaited<ReturnType<typeof abrirPagina>>;

/** Uma gravação de cada tela: como chegar ao envio e o que a API responde. */
interface Gravacao {
  nome: string;
  endereco: string;
  /** Outra aba da mesma tela, quando há. */
  aba?: string;
  enviar: (tela: Pagina) => void | Promise<void>;
  chamada: [metodo: string, url: string];
  resposta: object | null;
  confirmacao: string;
}

const cofrinho = {
  id: 3,
  nome: 'Viagem',
  titular: 1,
  objetivo: null,
  saldoInicial: 0,
  meta: 100,
  ativo: true,
};
const conta = {
  id: 1,
  data: '2027-03-10',
  categoriaId: 1,
  descricao: 'Internet',
  valor: 99.9,
  forma: 1,
  pessoa: 1,
  vencimento: '2027-03-10',
  serieId: 4,
  situacao: 1,
};
const fatura = {
  cartaoId: 7,
  mesReferencia: '2027-03-01',
  total: 60,
  fechamento: '2027-03-10',
  vencimento: '2027-03-17',
  paga: false,
  dataPagamento: null,
  compras: [],
};

function abrirListasDeSaida(tela: Pagina): void {
  tela.responder('GET', '/api/categorias?ativas=true', CATEGORIAS);
  tela.responder('GET', '/api/cartoes', CARTOES);
  tela.responder('GET', '/api/cofrinhos', [cofrinho]);
}

async function abrirFatura(tela: Pagina): Promise<void> {
  tela.responder('GET', '/api/alertas', []);
  tela.responder('GET', '/api/cartoes', CARTOES);
  tela.responder('GET', '/api/categorias', CATEGORIAS);
  tela.responder('GET', '/api/cartoes/7/faturas?ano=2027&mes=3', [fatura]);
  tela.clicar('Marcar fatura como paga');
  tela.clicar('Confirmar pagamento');
}

const FATURA: Gravacao = {
  nome: 'Contas e faturas, fatura',
  endereco: '/contas/faturas?cartao=7&ano=2027&mes=3',
  aba: 'Contas fixas',
  enviar: abrirFatura,
  chamada: ['POST', '/api/cartoes/7/faturas/2027-03/pagar'],
  resposta: { ...fatura, paga: true, dataPagamento: '2027-03-17' },
  confirmacao: 'marcada como paga em 17/03/2027',
};

const VIRADA: Gravacao = {
  nome: 'Virar o ano',
  endereco: '/virar-ano',
  enviar: (tela) => {
    tela.digitar('Ano de destino', '2031');
    tela.clicar('Virar o ano');
    tela.clicar('Confirmar');
  },
  chamada: ['POST', '/api/anos/2031/virar'],
  resposta: { ano: 2031, totalDeSaidas: 0, series: [] },
  confirmacao: 'Virada para 2031',
};

const GRAVACOES: Gravacao[] = [
  {
    nome: 'Lançar, saída',
    endereco: '/lancar/saida',
    aba: 'Entrada',
    enviar: (tela) => {
      abrirListasDeSaida(tela);
      tela.digitar('Valor (R$)', '10');
      tela.clicar('Lançar saída');
    },
    chamada: ['POST', '/api/saidas'],
    resposta: { id: 1, data: '2027-03-05', descricao: 'Pão', valor: 10 },
    confirmacao: 'Saída lançada: Pão',
  },
  {
    nome: 'Lançar, entrada',
    endereco: '/lancar/entrada',
    aba: 'Transferência',
    enviar: (tela) => {
      tela.digitar('Valor (R$)', '10');
      tela.clicar('Lançar entrada');
    },
    chamada: ['POST', '/api/entradas'],
    resposta: { id: 1, data: '2027-03-05', tipo: 1, valor: 10, pessoa: 1, descricao: null },
    confirmacao: 'Entrada lançada',
  },
  {
    nome: 'Lançar, depósito',
    endereco: '/lancar/deposito',
    aba: 'Saída',
    enviar: (tela) => {
      tela.responder('GET', '/api/cofrinhos', [cofrinho]);
      tela.digitar('Valor (R$)', '10');
      tela.escolher('Cofrinho', tela.opcoes('Cofrinho')[1]);
      tela.clicar('Lançar depósito');
    },
    chamada: ['POST', '/api/cofrinhos/3/depositos'],
    resposta: { id: 1, data: '2027-03-05', valor: 10, cofrinhoId: 3, contaOrigem: 1 },
    confirmacao: 'Depósito lançado',
  },
  {
    nome: 'Lançar, transferência',
    endereco: '/lancar/transferencia',
    aba: 'Entrada',
    enviar: (tela) => {
      tela.digitar('Valor (R$)', '10');
      tela.clicar('Lançar transferência');
    },
    chamada: ['POST', '/api/transferencias'],
    resposta: { id: 1, data: '2027-03-05', valor: 10, descricao: 'Acerto', origem: 1, destino: 2 },
    confirmacao: 'Transferência lançada',
  },
  {
    nome: 'Contas e faturas, conta fixa',
    endereco: '/contas/fixas?ano=2027&mes=3',
    aba: 'Faturas',
    enviar: (tela) => {
      tela.responder('GET', '/api/alertas', []);
      tela.responder('GET', '/api/saidas?ano=2027&mes=3', [conta]);
      tela.responder('GET', '/api/cartoes', CARTOES);
      tela.responder('GET', '/api/cofrinhos', [cofrinho]);
      tela.clicar('Marcar como paga "Internet" de 10/03/2027');
      tela.clicar('Confirmar pagamento');
    },
    chamada: ['POST', '/api/saidas/1/pagar'],
    resposta: { ...conta, situacao: 2, dataPagamento: '2027-03-09' },
    confirmacao: 'marcada como paga em 09/03/2027',
  },
  FATURA,
  {
    nome: 'Cadastros, formulário',
    endereco: '/cadastros/categorias',
    aba: 'Cartões',
    enviar: async (tela) => {
      tela.responder('GET', '/api/categorias', CATEGORIAS);
      tela.clicar('Nova categoria');
      tela.digitar('Nome', 'Pets');
      tela.clicar('Salvar');
    },
    chamada: ['POST', '/api/categorias'],
    resposta: { id: 9, nome: 'Pets', ativa: true },
    confirmacao: 'Categoria "Pets" salva.',
  },
  {
    nome: 'Cadastros, desativar',
    endereco: '/cadastros/cofrinhos',
    aba: 'Categorias',
    enviar: (tela) => {
      tela.responder('GET', '/api/cofrinhos', [cofrinho]);
      tela.clicar('Desativar Viagem');
      tela.clicar('Desativar');
    },
    chamada: ['POST', '/api/cofrinhos/3/desativar'],
    resposta: null,
    confirmacao: 'Cofrinho "Viagem" desativado.',
  },
  {
    nome: 'Cadastros, saldo inicial',
    endereco: '/cadastros/saldo-inicial',
    aba: 'Cofrinhos',
    enviar: (tela) => {
      tela.responder('GET', '/api/configuracao', {
        anoInicial: 2027,
        saldoInicialContaAri: 1,
        saldoInicialContaAsafe: 2,
      });
      tela.clicar('Salvar');
    },
    chamada: ['PUT', '/api/configuracao'],
    resposta: { anoInicial: 2027, saldoInicialContaAri: 1, saldoInicialContaAsafe: 2 },
    confirmacao: 'Saldo inicial salvo.',
  },
  VIRADA,
  {
    nome: 'Importar planilha',
    endereco: '/importar',
    enviar: (tela) => {
      tela.digitar('Ano da planilha', '2031');
      tela.clicar('Importar');
    },
    chamada: ['POST', '/api/importacao?ano=2031'],
    resposta: {
      ano: 2031,
      totalLidas: 0,
      totalImportadas: 0,
      totalJaImportadas: 0,
      totalDivergentes: 0,
      totalIgnoradas: 0,
      abas: [],
      avisos: ['Aviso do relatório.'],
    },
    confirmacao: 'Aviso do relatório.',
  },
];

const REATIVACOES: Gravacao[] = [
  {
    nome: 'Cadastros, reativar categoria',
    endereco: '/cadastros/categorias',
    aba: 'Cofrinhos',
    enviar: (tela) => {
      tela.responder('GET', '/api/categorias', [{ id: 9, nome: 'Pets', ativa: false }]);
      tela.clicar('Reativar Pets');
    },
    chamada: ['POST', '/api/categorias/9/reativar'],
    resposta: null,
    confirmacao: 'Categoria "Pets" reativada.',
  },
  {
    nome: 'Cadastros, reativar cofrinho',
    endereco: '/cadastros/cofrinhos',
    aba: 'Categorias',
    enviar: (tela) => {
      tela.responder('GET', '/api/cofrinhos', [{ ...cofrinho, ativo: false }]);
      tela.clicar('Reativar Viagem');
    },
    chamada: ['POST', '/api/cofrinhos/3/reativar'],
    resposta: null,
    confirmacao: 'Cofrinho "Viagem" reativado.',
  },
];

/** D-66: o bloqueio da tela de Lançamentos (D-64, em gravacao.spec.ts) vale em todas as que gravam. */
describe('Sair de uma tela durante uma gravação', () => {
  afterEach(() => document.body.replaceChildren());

  async function enviar({ endereco, enviar }: Gravacao): Promise<Pagina> {
    const tela = await abrirPagina(endereco);
    await enviar(tela);
    expect(tela.texto()).not.toContain(AGUARDE);
    return tela;
  }

  /** Tenta a outra aba, quando há, e outra tela. */
  async function tentarSair(tela: Pagina, { aba }: Gravacao): Promise<void> {
    if (aba) {
      await tela.seguir(aba);
    }
    await tela.irPara('/painel');
  }

  async function esperaEConfirma(gravacao: Gravacao): Promise<void> {
    const tela = await enviar(gravacao);
    await tentarSair(tela, gravacao);
    expect(tela.endereco()).toBe(gravacao.endereco);
    expect(tela.texto()).toContain(AGUARDE);

    tela.responder(...gravacao.chamada, gravacao.resposta);
    expect(tela.texto()).toContain(gravacao.confirmacao);
    expect(tela.texto()).not.toContain(AGUARDE);

    await tela.irPara('/painel');
    expect(tela.endereco()).toMatch(/^\/painel/);
  }

  async function esperaERecusa(gravacao: Gravacao): Promise<void> {
    const tela = await enviar(gravacao);
    await tentarSair(tela, gravacao);

    tela.responder(...gravacao.chamada, erro422('Recusado pela API.'), 422);
    expect(tela.endereco()).toBe(gravacao.endereco);
    expect(tela.aviso()).toBe('Recusado pela API.');
    expect(tela.texto()).not.toContain(AGUARDE);

    await tela.irPara('/painel');
    expect(tela.endereco()).toMatch(/^\/painel/);
  }

  it.each(GRAVACOES)('T49A_$nome: espera, e a confirmação aparece', esperaEConfirma);
  it.each(GRAVACOES)('T49A_$nome: espera, e a recusa aparece', esperaERecusa);
  it.each(REATIVACOES)('T49B_$nome: espera, e a confirmação aparece', esperaEConfirma);
  it.each(REATIVACOES)('T49B_$nome: espera, e a recusa aparece', esperaERecusa);

  it('T49A_Faturas_TrocarDeCartaoOuDeMesPagando_Espera_EOsCamposVoltam', async () => {
    const tela = await enviar(FATURA);
    tela.escolher('Cartão', 'Inter (Asafe)');
    await tela.esperar();
    expect(tela.escolhido('Cartão')).toBe('Nubank (Ari)');

    const mes = document.querySelector<HTMLSelectElement>('[aria-label="Mês"]')!;
    mes.value = '8';
    mes.dispatchEvent(new Event('change'));
    await tela.esperar();
    expect(mes.value).toBe('3');
    expect(tela.endereco()).toBe(FATURA.endereco);
    expect(tela.texto()).toContain(AGUARDE);

    tela.responder(...FATURA.chamada, FATURA.resposta);
    expect(tela.texto()).toContain(FATURA.confirmacao);
  });

  it('T49A_VoltarDoNavegador_DuranteAGravacao_Espera', async () => {
    const tela = await abrirPagina('/cadastros/saldo-inicial');
    await tela.irPara(VIRADA.endereco);
    await VIRADA.enviar(tela);

    await tela.voltar();
    expect(tela.endereco()).toBe(VIRADA.endereco);
    expect(tela.texto()).toContain(AGUARDE);

    tela.responder(...VIRADA.chamada, VIRADA.resposta);
    expect(tela.texto()).toContain(VIRADA.confirmacao);

    await tela.voltar();
    expect(tela.endereco()).toBe('/cadastros/saldo-inicial');
  });

  it('T49A_SemGravacao_SairContinuaLivre', async () => {
    const tela = await abrirPagina('/lancar/entrada');
    tela.digitar('Valor (R$)', '10');
    await tela.seguir('Transferência');
    expect(tela.endereco()).toBe('/lancar/transferencia');

    await tela.irPara('/virar-ano');
    tela.digitar('Ano de destino', '2031');
    tela.clicar('Virar o ano');
    await tela.irPara('/importar');
    expect(tela.endereco()).toBe('/importar');
    expect(tela.texto()).not.toContain(AGUARDE);
  });
});
