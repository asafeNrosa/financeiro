import {
  Component,
  ElementRef,
  afterRenderEffect,
  computed,
  effect,
  inject,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { Subscription } from 'rxjs';
import { lerMensagem } from '../../../core/envio';
import { escreverPercentual, escreverReais } from '../../../core/numeros';
import { ItemDoDetalhamento, PainelApi } from '../../../core/painel-api';
import { escreverPeriodo } from '../../../core/periodo';
import { FiltrosDoPainel } from '../filtros-do-painel';
import { Desenhista, escreverAgrupados } from '../graficos/desenho';

/** RF-17 e H-13: gráfico e tabela dos itens, como a API devolve, sem conta nenhuma (D-45, D-62). */
@Component({
  selector: 'app-detalhamento',
  templateUrl: './detalhamento.html',
  styleUrl: './detalhamento.css',
})
export class Detalhamento {
  private readonly api = inject(PainelApi);
  private readonly filtros = inject(FiltrosDoPainel).filtrosDoPeriodo;
  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('canvas');
  private consulta?: Subscription;

  /** Nulos enquanto a resposta dos filtros atuais não chega. */
  protected readonly itens = signal<ItemDoDetalhamento[] | null>(null);
  protected readonly erro = signal('');

  protected readonly anoInteiro = computed(() => this.filtros().mes === null);
  protected readonly periodo = computed(() => {
    const { ano, mes } = this.filtros();
    return mes === null ? `${ano}` : escreverPeriodo({ ano, mes });
  });
  /** RN-15: sem categoria, a API corta nos 14 maiores e pode repetir a descrição. */
  protected readonly semCategoria = computed(() => this.filtros().categoriaId === null);

  protected readonly escreverReais = escreverReais;
  protected readonly escreverPercentual = escreverPercentual;
  protected readonly escreverAgrupados = escreverAgrupados;

  constructor() {
    effect(() => {
      this.filtros();
      untracked(() => this.carregar());
    });
    afterRenderEffect((aoLimpar) => {
      const canvas = this.canvas();
      const itens = this.itens();
      if (!canvas || !itens) {
        return;
      }
      const desenho = Desenhista.desenharItens(
        canvas.nativeElement,
        itens,
        untracked(this.semCategoria),
      );
      aoLimpar(() => desenho.destroy());
    });
  }

  /** Uma consulta nova cancela a anterior, como nos indicadores (D-60). */
  protected carregar(): void {
    this.consulta?.unsubscribe();
    this.itens.set(null);
    this.erro.set('');
    this.consulta = this.api.obterDetalhamento(this.filtros()).subscribe({
      next: (itens) => this.itens.set(itens),
      error: (erro: unknown) => this.erro.set(lerMensagem(erro)),
    });
  }
}
