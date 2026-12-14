import { Component, computed, input, output } from '@angular/core';
import { Envio } from '../../core/envio';
import { Escopo } from '../../core/lancamentos-api';
import { Confirmacao } from '../../shared/confirmacao';

export interface LancamentoNaTabela {
  id: number;
  serieId?: number | null;
}

export interface Coluna<T> {
  titulo: string;
  valor: (item: T) => string;
  etiqueta?: (item: T) => string;
  numero?: boolean;
}

/** Tabela dos quatro tipos de lançamento, com editar e excluir em cada linha (D-58). */
@Component({
  selector: 'app-tabela-de-lancamentos',
  imports: [Confirmacao],
  templateUrl: './tabela-de-lancamentos.html',
  styles: `
    td > .acoes {
      flex-wrap: nowrap;
    }
  `,
})
export class TabelaDeLancamentos<T extends LancamentoNaTabela> {
  readonly itens = input.required<readonly T[]>();
  readonly colunas = input.required<readonly Coluna<T>[]>();
  /** Como o lançamento aparece nos botões e na pergunta de exclusão. */
  readonly descrever = input.required<(item: T) => string>();
  readonly ocupado = input.required<boolean>();
  readonly confirmando = input.required<number | undefined>();
  readonly envio = input.required<Envio>();

  readonly editar = output<T>();
  readonly pedirExclusao = output<T>();
  readonly excluir = output<{ item: T; escopo?: Escopo }>();
  readonly cancelar = output();

  protected readonly largura = computed(() => this.colunas().length + 1);
}
