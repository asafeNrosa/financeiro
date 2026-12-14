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
    <select
      aria-label="Mês"
      (change)="ir({ ano: periodo().ano, mes: +mesEscolhido.value })"
      #mesEscolhido
    >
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
      (change)="irParaAno(anoDigitado)"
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
  `,
})
export class SeletorDeMes {
  private readonly router = inject(Router);

  readonly periodo = input.required<Periodo>();
  protected readonly anterior = computed(() => mesVizinho(this.periodo(), -1));
  protected readonly proximo = computed(() => mesVizinho(this.periodo(), 1));
  protected readonly meses = MESES;

  /** Sem caminho, o roteador fica na mesma aba e troca só o mês. */
  protected ir({ ano, mes }: Periodo): void {
    void this.router.navigate([], { queryParams: { ano, mes }, queryParamsHandling: 'merge' });
  }

  /** Ano que não existe volta ao que estava. */
  protected irParaAno(campo: HTMLInputElement): void {
    const ano = lerAno(campo.value);
    if (ano === null) {
      campo.value = `${this.periodo().ano}`;
      return;
    }
    this.ir({ ano, mes: this.periodo().mes });
  }
}
