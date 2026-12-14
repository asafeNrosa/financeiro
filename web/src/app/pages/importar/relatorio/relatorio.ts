import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { LinhaImportada, RelatorioDaImportacao } from '../../../core/importacao-api';
import { escreverReais } from '../../../core/numeros';
import { MESES } from '../../../core/periodo';
import { FocoInicial } from '../../../shared/foco-inicial';

/** Relatório da importação, como a API devolve: contagens no topo e detalhes recolhíveis (D-63). */
@Component({
  selector: 'app-relatorio',
  imports: [FocoInicial, NgTemplateOutlet],
  templateUrl: './relatorio.html',
  styleUrl: './relatorio.css',
})
export class Relatorio {
  readonly arquivo = input.required<string>();
  readonly relatorio = input.required<RelatorioDaImportacao>();

  protected readonly nadaNovo = computed(() => {
    const { totalImportadas, totalJaImportadas, totalDivergentes } = this.relatorio();
    return totalImportadas === 0 && totalDivergentes === 0 && totalJaImportadas > 0;
  });

  protected readonly escreverReais = escreverReais;

  protected nomeDoMes(mes: number | null): string {
    return mes === null ? '—' : MESES[mes - 1];
  }

  /** Dá tipo às linhas dentro do `ng-template`, que os recebe como `any`. */
  protected comoLinhas(linhas: unknown): LinhaImportada[] {
    return linhas as LinhaImportada[];
  }
}
