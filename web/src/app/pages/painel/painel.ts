import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { lerMensagem } from '../../core/envio';
import { escreverReais } from '../../core/numeros';
import { Indicadores, PainelApi } from '../../core/painel-api';
import { MESES, escreverPeriodo } from '../../core/periodo';
import { BarraDeFiltros } from './barra-de-filtros';
import { Detalhamento } from './detalhamento/detalhamento';
import { FiltrosDoPainel } from './filtros-do-painel';
import { Graficos } from './graficos/graficos';

interface Indicador {
  campo: keyof Indicadores;
  nome: string;
  ajuda: string;
}

/** RF-15 e RF-16: os 7 indicadores e os filtros. Nenhum valor é calculado aqui (D-04, D-60). */
@Component({
  selector: 'app-painel',
  imports: [BarraDeFiltros, Graficos, Detalhamento],
  providers: [FiltrosDoPainel],
  templateUrl: './painel.html',
  styleUrl: './painel.css',
})
export class Painel {
  private readonly api = inject(PainelApi);
  private readonly filtros = inject(FiltrosDoPainel).filtros;
  private consulta?: Subscription;

  /** Nulos enquanto a resposta dos filtros atuais não chega. */
  protected readonly indicadores = signal<Indicadores | null>(null);
  protected readonly erro = signal('');

  protected readonly grupos = computed<{ titulo: string; indicadores: Indicador[] }[]>(() => [
    { titulo: `Saldos no ${this.nomeDaPosicao()}`, indicadores: SALDOS },
    { titulo: `Totais de ${this.nomeDoPeriodo()}`, indicadores: TOTAIS },
  ]);

  private readonly nomeDoPeriodo = computed(() => {
    const { ano, mes } = this.filtros();
    return mes === null ? `${ano}` : escreverPeriodo({ ano, mes });
  });

  /** Sem posição, a API usa o fim do mês pedido ou de dezembro (D-42). */
  private readonly nomeDaPosicao = computed(() => {
    const { ano, mes, posicao } = this.filtros();
    return posicao === 'inicio'
      ? `início de ${ano}`
      : `fim de ${escreverPeriodo({ ano, mes: Number(posicao ?? mes ?? MESES.length) })}`;
  });

  protected readonly escreverReais = escreverReais;

  constructor() {
    effect(() => {
      this.filtros();
      untracked(() => this.carregar());
    });
  }

  /** Uma consulta nova cancela a anterior: a resposta atrasada não troca os valores. */
  protected carregar(): void {
    this.consulta?.unsubscribe();
    this.indicadores.set(null);
    this.erro.set('');
    this.consulta = this.api.obterIndicadores(this.filtros()).subscribe({
      next: (indicadores) => this.indicadores.set(indicadores),
      error: (erro: unknown) => this.erro.set(lerMensagem(erro)),
    });
  }
}

const SALDOS: Indicador[] = [
  { campo: 'disponivel', nome: 'Disponível', ajuda: 'Dinheiro nas contas.' },
  { campo: 'reservado', nome: 'Reservado', ajuda: 'Dinheiro nos cofrinhos.' },
  {
    campo: 'comprometido',
    nome: 'Comprometido',
    ajuda: 'Dívidas e faturas dos meses seguintes.',
  },
  { campo: 'patrimonio', nome: 'Patrimônio', ajuda: 'Disponível mais Reservado.' },
  { campo: 'saldoLivre', nome: 'Saldo livre', ajuda: 'Disponível menos Comprometido.' },
];

const TOTAIS: Indicador[] = [
  { campo: 'entradas', nome: 'Total de entradas', ajuda: 'Tudo o que entrou nas contas.' },
  {
    campo: 'saidas',
    nome: 'Total de saídas',
    ajuda: 'Por competência: a compra no crédito conta no mês da compra.',
  },
];
