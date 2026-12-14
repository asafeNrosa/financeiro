import {
  BarController,
  BarElement,
  CategoryScale,
  CategoryScaleOptions,
  Chart,
  ChartConfiguration,
  LineController,
  LineElement,
  LinearScale,
  LinearScaleOptions,
  PointElement,
  Scale,
  Tooltip,
} from 'chart.js';
import { escreverPercentual, escreverReais } from '../../../core/numeros';
import { ItemDoDetalhamento } from '../../../core/painel-api';
import { MESES } from '../../../core/periodo';
import { DadosDoGrafico, Serie } from './montagem';

// Só as partes usadas, para não carregar o Chart.js inteiro (C-05, D-61).
Chart.register(
  BarController,
  BarElement,
  CategoryScale,
  LineController,
  LineElement,
  LinearScale,
  PointElement,
  Tooltip,
);

// A mesma letra da página (styles.css).
Chart.defaults.font.family = "system-ui, 'Segoe UI', Roboto, Ubuntu, sans-serif";

const formatoDoEixo = new Intl.NumberFormat('pt-BR', {
  style: 'currency',
  currency: 'BRL',
  notation: 'compact',
  minimumFractionDigits: 0,
  maximumFractionDigits: 1,
});

/** "R$ 7,5 mil". Só no eixo: a dica e a tabela trazem as 2 casas. */
export function abreviarReais(valor: number): string {
  return formatoDoEixo.format(valor);
}

/** "jan", "fev"... */
export const MESES_CURTOS = MESES.map((nome) => nome.slice(0, 3).toLowerCase());

/** Abaixo disso, em px, o desenho é o do celular (D-64). */
const LARGURA_ESTREITA = 480;

/** No celular, o rótulo que não cabe é pulado, e não girado: a dica e a tabela têm todos. */
const semGirar = ({ chart, options }: Scale<CategoryScaleOptions | LinearScaleOptions>) => {
  options.ticks.maxRotation = chart.width < LARGURA_ESTREITA ? 0 : 50;
};

const TRACOS = [[], [8, 4], [2, 3]];

type Pintura = string | CanvasPattern;

/** O que muda de um gráfico para outro. Não desenha nada: serve também aos testes. */
export function configurar(
  { tipo, series }: DadosDoGrafico,
  lerCor: (variavel: string) => string,
  texturizar: (cor: string, textura: number) => Pintura = (cor) => cor,
): ChartConfiguration<'bar' | 'line', number[], string> {
  const empilhado = tipo === 'empilhadas';
  const texto = lerCor('--texto-suave');
  const fundo = lerCor('--branco');

  const emLinha = (serie: Serie, cor: string) => ({
    type: 'line' as const,
    borderColor: cor,
    backgroundColor: cor,
    borderWidth: serie.destaque ? 4 : 2,
    borderDash: TRACOS[serie.textura],
    pointRadius: 4,
    pointHoverRadius: 6,
    pointBorderColor: fundo,
    pointBorderWidth: 1,
  });
  const emBarra = (serie: Serie, cor: string) => ({
    type: 'bar' as const,
    backgroundColor: texturizar(cor, serie.textura),
    maxBarThickness: empilhado ? 40 : 24,
    // Respiro da cor do fundo entre barras encostadas.
    borderColor: fundo,
    borderWidth: empilhado ? { top: 2 } : { left: 1, right: 1 },
    borderRadius: empilhado ? 0 : { topLeft: 4, topRight: 4 },
  });

  return {
    type: tipo === 'linhas' ? 'line' : 'bar',
    data: {
      labels: MESES_CURTOS,
      datasets: series.map((serie) => {
        const cor = lerCor(serie.cor);
        return {
          label: serie.nome,
          data: [...serie.valores],
          ...(tipo === 'linhas' ? emLinha(serie, cor) : emBarra(serie, cor)),
        };
      }),
    },
    options: {
      animation: false,
      responsive: true,
      maintainAspectRatio: false,
      color: texto,
      // A dica traz o mês inteiro, sem precisar acertar a marca.
      interaction: { mode: 'index', intersect: false },
      scales: {
        x: {
          stacked: empilhado,
          grid: { display: false },
          ticks: { color: texto },
          beforeCalculateLabelRotation: semGirar,
        },
        y: {
          stacked: empilhado,
          beginAtZero: true,
          border: { display: false },
          grid: { color: ({ tick }) => (tick?.value === 0 ? texto : lerCor('--borda')) },
          ticks: {
            color: texto,
            maxTicksLimit: 7,
            callback: (valor) => abreviarReais(Number(valor)),
          },
        },
      },
      plugins: {
        tooltip: {
          filter: ({ raw }) => !empilhado || raw !== 0,
          callbacks: {
            title: ([item]) => (item ? MESES[item.dataIndex] : ''),
            label: ({ dataset, raw }) => `${dataset.label}: ${escreverReais(Number(raw))}`,
            labelColor: ({ datasetIndex }) => {
              const { cor, textura } = series[datasetIndex];
              const pintura = tipo === 'linhas' ? lerCor(cor) : texturizar(lerCor(cor), textura);
              return { borderColor: fundo, backgroundColor: pintura as string };
            },
          },
        },
      },
    },
  };
}

const LETRAS_NO_EIXO = 24;
const LETRAS_NO_CELULAR = 14;

const encurtar = (nome: string, letras = LETRAS_NO_EIXO) =>
  nome.length > letras ? `${nome.slice(0, letras - 1).trimEnd()}…` : nome;

/** Os nomes do eixo no celular, para sobrar largura para as barras (D-64). */
export function encurtarRotulo(rotulo: string | string[], largura: number): string | string[] {
  if (largura >= LARGURA_ESTREITA) {
    return rotulo;
  }
  return Array.isArray(rotulo)
    ? rotulo.map((linha) => encurtar(linha, LETRAS_NO_CELULAR))
    : encurtar(rotulo, LETRAS_NO_CELULAR);
}

/** "Demais itens" não tem categoria: diz quantos itens soma (RN-15, D-62). */
export function escreverAgrupados(quantidade: number): string {
  return quantidade === 1 ? '1 item somado' : `${quantidade} itens somados`;
}

const categoriaOuAgrupados = ({ categoria, itensAgrupados }: ItemDoDetalhamento) =>
  itensAgrupados === null ? (categoria ?? '') : escreverAgrupados(itensAgrupados);

/** Barras horizontais do detalhamento, na ordem da API (D-62). Também não desenha nada. */
export function configurarItens(
  itens: readonly ItemDoDetalhamento[],
  comCategoria: boolean,
  lerCor: (variavel: string) => string,
): ChartConfiguration<'bar', number[], string | string[]> {
  const texto = lerCor('--texto-suave');
  return {
    type: 'bar',
    data: {
      labels: itens.map((item) =>
        comCategoria
          ? [encurtar(item.descricao), encurtar(categoriaOuAgrupados(item))]
          : encurtar(item.descricao),
      ),
      datasets: [
        {
          data: itens.map(({ valor }) => valor),
          backgroundColor: itens.map(({ itensAgrupados }) =>
            lerCor(itensAgrupados === null ? '--serie-1' : '--serie-neutra'),
          ),
          maxBarThickness: 24,
          borderRadius: { topRight: 4, bottomRight: 4 },
        },
      ],
    },
    options: {
      indexAxis: 'y',
      animation: false,
      responsive: true,
      maintainAspectRatio: false,
      interaction: { mode: 'index', axis: 'y', intersect: false },
      scales: {
        x: {
          beforeCalculateLabelRotation: semGirar,
          beginAtZero: true,
          border: { display: false },
          grid: { color: lerCor('--borda') },
          ticks: {
            color: texto,
            maxTicksLimit: 6,
            callback: (valor) => abreviarReais(Number(valor)),
          },
        },
        // Todos os nomes aparecem: quem cresce é a altura.
        y: {
          grid: { display: false },
          ticks: {
            color: texto,
            autoSkip: false,
            callback(valor) {
              return encurtarRotulo(this.getLabelForValue(Number(valor)), this.chart.width);
            },
          },
        },
      },
      plugins: {
        tooltip: {
          displayColors: false,
          callbacks: {
            title: ([ponto]) => (ponto ? itens[ponto.dataIndex].descricao : ''),
            label: ({ dataIndex }) => {
              const item = itens[dataIndex];
              return [
                categoriaOuAgrupados(item),
                `${escreverReais(item.valor)} (${escreverPercentual(item.percentual)})`,
              ];
            },
          },
        },
      },
    },
  };
}

/** Desenha no canvas. Quem chama destrói o que recebe (D-61). */
export class Desenhista {
  static desenhar(canvas: HTMLCanvasElement, dados: DadosDoGrafico): Chart {
    const estilo = getComputedStyle(canvas);
    return new Chart(
      canvas,
      configurar(dados, (variavel) => estilo.getPropertyValue(variavel).trim(), listrar),
    ) as Chart;
  }

  static desenharItens(
    canvas: HTMLCanvasElement,
    itens: readonly ItemDoDetalhamento[],
    comCategoria: boolean,
  ): Chart {
    const estilo = getComputedStyle(canvas);
    return new Chart(
      canvas,
      configurarItens(itens, comCategoria, (variavel) => estilo.getPropertyValue(variavel).trim()),
    ) as Chart;
  }
}

/** Listras na diagonal, para um lado ou para o outro, sobre a cor da série. */
function listrar(cor: string, textura: number): Pintura {
  if (textura === 0) {
    return cor;
  }
  const lado = 8;
  const azulejo = document.createElement('canvas');
  azulejo.width = azulejo.height = lado;
  const pincel = azulejo.getContext('2d')!;
  pincel.fillStyle = cor;
  pincel.fillRect(0, 0, lado, lado);
  if (textura === 2) {
    pincel.setTransform(-1, 0, 0, 1, lado, 0);
  }
  pincel.strokeStyle = 'rgba(255, 255, 255, 0.75)';
  pincel.lineWidth = 2;
  pincel.beginPath();
  for (const inicio of [-lado, 0, lado]) {
    pincel.moveTo(inicio - 1, lado + 1);
    pincel.lineTo(inicio + lado + 1, -1);
  }
  pincel.stroke();
  return pincel.createPattern(azulejo, 'repeat')!;
}
