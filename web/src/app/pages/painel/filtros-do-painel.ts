import { Injectable, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { PESSOAS } from '../../core/cadastros-api';
import { FORMAS_SEM_PESSOA } from '../../core/formas';
import {
  Filtros,
  FiltrosDasSeries,
  FiltrosDoDetalhamento,
  parametros,
} from '../../core/painel-api';
import { lerAno, lerPeriodo } from '../../core/periodo';

/**
 * Estado dos filtros do painel, para os indicadores, os gráficos (T-45) e o detalhamento (T-46).
 * O endereço é a única fonte: `filtros` lê e `mudar` escreve nele (D-60). A página do painel o fornece.
 */
@Injectable()
export class FiltrosDoPainel {
  private readonly router = inject(Router);
  private readonly rota = inject(ActivatedRoute);
  private readonly endereco = toSignal(this.rota.queryParamMap, { requireSync: true });

  /** Só avisa quando algum filtro muda de verdade. */
  readonly filtros = computed(() => lerFiltros(this.endereco()), { equal: iguais });

  /** Os das séries anuais: mudar só o mês ou a posição não avisa (D-44, D-61). */
  readonly filtrosDoAno = computed<FiltrosDasSeries>(
    () => {
      const { ano, pessoa, categoriaId, forma, cartaoId } = this.filtros();
      return { ano, pessoa, categoriaId, forma, cartaoId };
    },
    { equal: iguais },
  );

  /** Os do detalhamento: mudar só a posição não avisa (D-45, D-62). */
  readonly filtrosDoPeriodo = computed<FiltrosDoDetalhamento>(
    () => {
      const { ano, mes, pessoa, categoriaId, forma, cartaoId } = this.filtros();
      return { ano, mes, pessoa, categoriaId, forma, cartaoId };
    },
    { equal: iguais },
  );

  mudar(mudanca: Partial<Filtros>): void {
    void this.router.navigate([], {
      relativeTo: this.rota,
      queryParams: parametros({ ...this.filtros(), ...mudanca }),
    });
  }
}

const iguais = (a: object, b: object) => JSON.stringify(a) === JSON.stringify(b);

/** Valor que não existe é ignorado. Sem ano, o mês de hoje; com ano e sem mês, o ano inteiro. */
function lerFiltros(endereco: ParamMap): Filtros {
  const numero = (nome: string) => {
    const texto = endereco.get(nome) ?? '';
    return /^[1-9]\d{0,8}$/.test(texto) ? Number(texto) : null;
  };
  const umDos = (nome: string, valores: readonly number[]) => {
    const lido = numero(nome);
    return lido !== null && valores.includes(lido) ? lido : null;
  };
  const mes = (nome: string) => umDos(nome, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]);

  const ano = lerAno(endereco.get('ano') ?? '');
  const periodo = ano === null ? lerPeriodo(undefined, undefined) : { ano, mes: mes('mes') };
  const posicao = endereco.get('posicao') === 'inicio' ? 'inicio' : mes('posicao');
  return {
    ...periodo,
    posicao: posicao === null ? null : `${posicao}`,
    pessoa: umDos(
      'pessoa',
      PESSOAS.map(({ valor }) => valor),
    ),
    categoriaId: numero('categoriaId'),
    forma: umDos(
      'forma',
      FORMAS_SEM_PESSOA.map(({ valor }) => valor),
    ),
    cartaoId: numero('cartaoId'),
  };
}
