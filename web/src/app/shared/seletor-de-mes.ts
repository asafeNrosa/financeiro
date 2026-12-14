import { Component, computed, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MESES, Periodo, lerAno, mesVizinho } from '../core/periodo';

/** Troca o mês que está no endereço e mantém a aba e o resto do endereço (D-58, D-59). */
@Component({
  selector: 'app-seletor-de-mes',
  imports: [RouterLink],
  template: `
    <a
      class="botao secundario"
      [routerLink]="[]"
      [queryParams]="anterior()"
      queryParamsHandling="merge"
      >‹ Mês anterior</a
    >
    <select aria-label="Mês" (change)="escolher(mesEscolhido, anoDigitado)" #mesEscolhido>
      @for (nome of meses; track nome) {
        <option [value]="$index + 1" [selected]="$index + 1 === periodo().mes">{{ nome }}</option>
      }
    </select>
    <input
      aria-label="Ano"
      inputmode="numeric"
      autocomplete="off"
      maxlength="4"
      [value]="periodo().ano"
      (change)="escolher(mesEscolhido, anoDigitado)"
      #anoDigitado
    />
    <a
      class="botao secundario"
      [routerLink]="[]"
      [queryParams]="proximo()"
      queryParamsHandling="merge"
      >Próximo mês ›</a
    >
  `,
  styles: `
    :host {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.5rem;
      margin-bottom: 1.5rem;
    }

    select {
      width: auto;
    }

    input {
      width: 5rem;
    }

    @media (max-width: 639.98px) {
      :host {
        display: grid;
        grid-template: 'anterior proximo' 'mes ano' / 1fr 1fr;
      }

      a {
        justify-content: center;
        padding-inline: 0.5rem;
        grid-area: anterior;
      }

      a:last-child {
        grid-area: proximo;
      }

      select,
      input {
        width: 100%;
      }
    }
  `,
})
export class SeletorDeMes {
  private readonly router = inject(Router);

  readonly periodo = input.required<Periodo>();
  protected readonly anterior = computed(() => mesVizinho(this.periodo(), -1));
  protected readonly proximo = computed(() => mesVizinho(this.periodo(), 1));
  protected readonly meses = MESES;

  /**
   * Sem caminho, o roteador fica na mesma aba e troca só o mês. Ano que não existe, ou troca que a
   * tela recusou (D-64), volta ao que estava.
   */
  protected async escolher(mes: HTMLSelectElement, ano: HTMLInputElement): Promise<void> {
    const queryParams = { ano: lerAno(ano.value), mes: +mes.value };
    const trocou =
      queryParams.ano !== null &&
      (await this.router.navigate([], { queryParams, queryParamsHandling: 'merge' }));
    if (!trocou) {
      mes.value = `${this.periodo().mes}`;
      ano.value = `${this.periodo().ano}`;
    }
  }
}
