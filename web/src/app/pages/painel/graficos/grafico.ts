import {
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  input,
  signal,
  viewChild,
} from '@angular/core';
import type { Chart } from 'chart.js';
import { escreverReais } from '../../../core/numeros';
import { MESES } from '../../../core/periodo';
import { Desenhista } from './desenho';
import { DadosDoGrafico, temValor } from './montagem';

const NOME_DO_TIPO = {
  linhas: 'linhas',
  barras: 'barras',
  empilhadas: 'barras empilhadas',
};

/** Um gráfico com título, legenda clicável, texto alternativo e a tabela dos mesmos valores (D-61). */
@Component({
  selector: 'app-grafico',
  templateUrl: './grafico.html',
  styleUrl: './grafico.css',
})
export class Grafico {
  readonly dados = input.required<DadosDoGrafico>();
  readonly ano = input.required<number>();

  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('canvas');
  private desenho?: Chart;

  protected readonly vazio = computed(() => !this.dados().series.some(temValor));
  protected readonly alternativo = computed(() => {
    const { tipo, titulo, series } = this.dados();
    const nomes =
      series.length > 3 ? `${series.length} séries` : series.map(({ nome }) => nome).join(', ');
    return `${titulo}: gráfico de ${NOME_DO_TIPO[tipo]} por mês em ${this.ano()}, com ${nomes}. Os valores estão em “Ver como tabela”.`;
  });
  /** Posição das séries que a pessoa escondeu pela legenda. */
  protected readonly escondidas = signal<ReadonlySet<number>>(new Set());

  protected readonly meses = MESES;
  protected readonly escreverReais = escreverReais;

  constructor() {
    afterRenderEffect((aoLimpar) => {
      const canvas = this.canvas();
      const dados = this.dados();
      if (!canvas) {
        return;
      }
      const desenho = Desenhista.desenhar(canvas.nativeElement, dados);
      this.desenho = desenho;
      aoLimpar(() => desenho.destroy());
    });
  }

  protected alternar(posicao: number): void {
    const escondidas = new Set(this.escondidas());
    const mostrar = escondidas.delete(posicao);
    if (!mostrar) {
      escondidas.add(posicao);
    }
    this.escondidas.set(escondidas);
    this.desenho?.setDatasetVisibility(posicao, mostrar);
    this.desenho?.update();
  }
}
