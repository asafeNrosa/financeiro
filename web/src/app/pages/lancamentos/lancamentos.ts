import { Component, computed, inject, input } from '@angular/core';
import { Router, RouterLink, RouterOutlet } from '@angular/router';
import { MESES, Periodo, lerAno, lerPeriodo, mesVizinho } from '../../core/periodo';
import { Abas } from '../../shared/abas';

/** RF-12: lançamentos do mês, em abas por tipo. O mês fica no endereço (D-58). */
@Component({
  selector: 'app-lancamentos',
  imports: [Abas, RouterLink, RouterOutlet],
  template: `
    <h1>Lançamentos</h1>
    <app-abas rotulo="Tipo de lançamento" [abas]="abas" />
    <div class="mes">
      <a class="botao secundario" [routerLink]="[]" [queryParams]="anterior()">‹ Mês anterior</a>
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
      <a class="botao secundario" [routerLink]="[]" [queryParams]="proximo()">Próximo mês ›</a>
    </div>
    <router-outlet />
  `,
  styles: `
    .mes {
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
export class Lancamentos {
  private readonly router = inject(Router);

  readonly ano = input<string>();
  readonly mes = input<string>();
  protected readonly periodo = computed(() => lerPeriodo(this.ano(), this.mes()));
  protected readonly anterior = computed(() => mesVizinho(this.periodo(), -1));
  protected readonly proximo = computed(() => mesVizinho(this.periodo(), 1));

  protected readonly meses = MESES;
  protected readonly abas = [
    { rota: 'saidas', texto: 'Saídas' },
    { rota: 'entradas', texto: 'Entradas' },
    { rota: 'depositos', texto: 'Depósitos' },
    { rota: 'transferencias', texto: 'Transferências' },
  ];

  /** Sem caminho, o roteador fica na mesma aba e troca só o mês. */
  protected ir({ ano, mes }: Periodo): void {
    void this.router.navigate([], { queryParams: { ano, mes } });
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
