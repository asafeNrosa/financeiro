import { nomeDaPessoa } from '../../../core/cadastros-api';
import { Series, Valores } from '../../../core/painel-api';

/** Uma linha ou um conjunto de barras. Os valores são os da API, sem conta nenhuma (D-61). */
export interface Serie {
  nome: string;
  valores: Valores;
  /** Variável CSS da cor. */
  cor: string;
  /** 0 é cheio; 1 e 2, listras (ou traço) para quando a cor se repete. */
  textura: number;
  destaque?: boolean;
}

export interface DadosDoGrafico {
  id: string;
  titulo: string;
  ajuda: string;
  tipo: 'linhas' | 'barras' | 'empilhadas';
  series: Serie[];
}

const CORES = 8;
const TEXTURAS = 3;

const fixa = (nome: string, valores: Valores, cor: string): Serie => ({
  nome,
  valores,
  cor,
  textura: 0,
});

/** A cor vem do id, para o filtro não trocar a cor de quem continua na tela. */
const doCadastro = (id: number, nome: string, valores: Valores): Serie => ({
  nome,
  valores,
  cor: `--serie-${((id - 1) % CORES) + 1}`,
  textura: Math.floor((id - 1) / CORES) % TEXTURAS,
});

export const temValor = ({ valores }: Serie) => valores.some((valor) => valor !== 0);

/** Cores das pessoas, iguais nos gastos e nas transferências (pela conta de origem). */
const COR_DA_ARI = '--serie-1';
const COR_DO_ASAFE = '--serie-2';
const CORES_DAS_PESSOAS: Record<number, string> = { 1: COR_DA_ARI, 2: COR_DO_ASAFE };

/** Os cartões começam depois delas: o cartão da Ari não pode sair com a cor do Asafe. */
const CORES_DE_PESSOA = 2;

/** RF-17 e H-12: os 7 gráficos, a partir das séries da API (D-44, D-61). */
export function montarGraficos(series: Series): DadosDoGrafico[] {
  const { entradasESaidas, evolucaoDoSaldo, evolucaoDosCofrinhos, transferencias } = series;
  return [
    {
      id: 'entradas-e-saidas',
      titulo: 'Entradas e saídas',
      ajuda:
        'Compra no crédito conta no mês da compra. Categoria, forma e cartão só mudam as saídas.',
      tipo: 'barras',
      series: [
        fixa('Entradas', entradasESaidas.entradas, '--serie-4'),
        fixa('Saídas', entradasESaidas.saidas, '--serie-1'),
      ],
    },
    {
      id: 'evolucao-do-saldo',
      titulo: 'Evolução do saldo',
      ajuda: 'No fim de cada mês. Categoria, forma e cartão não mudam o Disponível.',
      tipo: 'linhas',
      series: [
        fixa('Disponível', evolucaoDoSaldo.disponivel, '--serie-1'),
        fixa('Comprometido', evolucaoDoSaldo.comprometido, '--serie-2'),
        fixa('Saldo livre', evolucaoDoSaldo.saldoLivre, '--serie-4'),
      ],
    },
    {
      id: 'despesas-por-categoria',
      titulo: 'Despesas por categoria',
      ajuda: 'Compra no crédito conta no mês da compra. Só aparecem categorias com saídas no ano.',
      tipo: 'empilhadas',
      series: series.despesasPorCategoria
        .map(({ categoriaId, nome, valores }) => doCadastro(categoriaId, nome, valores))
        .filter(temValor),
    },
    {
      id: 'gastos-por-responsavel',
      titulo: 'Gastos por responsável',
      ajuda: 'Boleto, Dinheiro e A definir ficam sem responsável.',
      tipo: 'barras',
      series: series.gastosPorResponsavel.map(({ pessoa, valores }) =>
        pessoa === null
          ? fixa('Sem responsável', valores, '--serie-neutra')
          : fixa(nomeDaPessoa(pessoa), valores, CORES_DAS_PESSOAS[pessoa]),
      ),
    },
    {
      id: 'evolucao-dos-cofrinhos',
      titulo: 'Evolução dos cofrinhos',
      ajuda: 'No fim de cada mês. Só o filtro de responsável muda este gráfico.',
      tipo: 'linhas',
      series: [
        {
          ...fixa('Reservado (todos)', evolucaoDosCofrinhos.reservado, '--azul-petroleo'),
          destaque: true,
        },
        ...evolucaoDosCofrinhos.cofrinhos
          .map(({ cofrinhoId, nome, valores }) => doCadastro(cofrinhoId, nome, valores))
          .filter(temValor),
      ],
    },
    {
      id: 'faturas-dos-cartoes',
      titulo: 'Faturas dos cartões',
      ajuda: 'No mês do vencimento da fatura, paga ou não.',
      tipo: 'barras',
      series: series.faturasDosCartoes
        .map(({ cartaoId, nome, valores }) => doCadastro(cartaoId + CORES_DE_PESSOA, nome, valores))
        .filter(temValor),
    },
    {
      id: 'transferencias',
      titulo: 'Transferências',
      ajuda: 'Entre as contas do casal. Só o ano muda este gráfico.',
      tipo: 'barras',
      series: [
        fixa('Ari para Asafe', transferencias.ariParaAsafe, COR_DA_ARI),
        fixa('Asafe para Ari', transferencias.asafeParaAri, COR_DO_ASAFE),
      ],
    },
  ];
}
