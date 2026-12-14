import { Component, computed, inject } from '@angular/core';
import { forkJoin } from 'rxjs';
import { CadastrosApi, PESSOAS, nomeDaPessoa } from '../../core/cadastros-api';
import { FORMAS_SEM_PESSOA } from '../../core/formas';
import { MESES, lerAno } from '../../core/periodo';
import { Campo } from '../../shared/campo';
import { Opcoes } from '../lancar/lancamento';
import { FiltrosDoPainel } from './filtros-do-painel';

interface Opcao {
  valor: number;
  nome: string;
}

/** O filtro em uso que não está na lista continua visível, em vez de parecer "todos" (D-60). */
function comEscolhido(opcoes: Opcao[], escolhido: number | null): Opcao[] {
  return escolhido === null || opcoes.some(({ valor }) => valor === escolhido)
    ? opcoes
    : [...opcoes, { valor: escolhido, nome: 'Não encontrado' }];
}

/** RF-16: filtros do painel. Cada mudança vai para o endereço, e é ele que dispara a consulta (D-60). */
@Component({
  selector: 'app-barra-de-filtros',
  imports: [Campo],
  templateUrl: './barra-de-filtros.html',
  styles: `
    :host {
      display: block;
      margin: 1rem 0 1.5rem;
    }

    .campos {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(11rem, 100%), 1fr));
      gap: 1rem;
    }

    ul {
      margin: 1rem 0 0;
      padding-left: 1.25rem;
      color: var(--texto-suave);
      font-size: 0.9rem;
    }
  `,
})
export class BarraDeFiltros {
  private readonly cadastros = inject(CadastrosApi);
  protected readonly estado = inject(FiltrosDoPainel);
  protected readonly filtros = this.estado.filtros;

  protected readonly meses = MESES;
  protected readonly pessoas = PESSOAS;
  protected readonly listas = new Opcoes(() =>
    forkJoin({
      categorias: this.cadastros.listarCategorias(),
      cartoes: this.cadastros.listarCartoes(),
    }),
  );

  /** Só as ativas e a que já está no filtro (B-05). */
  protected readonly categorias = computed(() => {
    const escolhida = this.filtros().categoriaId;
    const opcoes = (this.listas.valor()?.categorias ?? [])
      .filter(({ id, ativa }) => ativa || id === escolhida)
      .map(({ id, nome, ativa }) => ({ valor: id, nome: ativa ? nome : `${nome} · desativada` }));
    return this.listas.valor() ? comEscolhido(opcoes, escolhida) : [];
  });

  protected readonly cartoes = computed(() => {
    const opcoes = (this.listas.valor()?.cartoes ?? []).map(({ id, nome, pessoa, ativo }) => ({
      valor: id,
      nome: `${nome} (${nomeDaPessoa(pessoa)})${ativo ? '' : ' · desativado'}`,
    }));
    return this.listas.valor() ? comEscolhido(opcoes, this.filtros().cartaoId) : [];
  });

  /** RN-01: forma sem dono só aparece em "Ambos". */
  protected readonly formas = computed(() => {
    const { pessoa, forma } = this.filtros();
    return FORMAS_SEM_PESSOA.filter(
      ({ valor, semDono }) => pessoa === null || !semDono || valor === forma,
    );
  });

  constructor() {
    this.listas.carregar();
  }

  /** Opção vazia é "todos". */
  protected mudar(
    nome: 'mes' | 'pessoa' | 'categoriaId' | 'forma' | 'cartaoId',
    escolhido: string,
  ): void {
    this.estado.mudar({ [nome]: escolhido === '' ? null : Number(escolhido) });
  }

  /** Ano que não existe volta ao que estava, como no seletor de mês. */
  protected mudarAno(campo: HTMLInputElement): void {
    const ano = lerAno(campo.value);
    if (ano === null) {
      campo.value = `${this.filtros().ano}`;
      return;
    }
    this.estado.mudar({ ano });
  }
}
