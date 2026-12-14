import { Injectable, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, ParamMap, Router } from '@angular/router';
import { PESSOAS } from '../../core/cadastros-api';
import { FORMAS_SEM_PESSOA } from '../../core/formas';
import { Filtros, parametros } from '../../core/painel-api';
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
  readonly filtros = computed(() => lerFiltros(this.endereco()), {
    equal: (a, b) => JSON.stringify(a) === JSON.stringify(b),
  });

  mudar(mudanca: Partial<Filtros>): void {
    void this.router.navigate([], {
      relativeTo: this.rota,
      queryParams: parametros({ ...this.filtros(), ...mudanca }),
    });
  }
}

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
