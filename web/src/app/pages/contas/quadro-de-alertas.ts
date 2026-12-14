import { Component, computed, inject } from '@angular/core';
import { Params, RouterLink } from '@angular/router';
import { Alerta, ROTULO_DO_ALERTA } from '../../core/contas-api';
import { escreverPeriodo, periodoDaData } from '../../core/periodo';
import { AlertasAtuais } from './alertas-atuais';

/** Onde a conta ou a fatura do alerta pode ser paga. */
interface Destino {
  rota: string;
  parametros: Params;
  texto: string;
}

function acharDestino({ saidaId, vencimento, cartaoId, mesReferencia }: Alerta): Destino | null {
  if (saidaId && vencimento) {
    const periodo = periodoDaData(vencimento);
    return {
      rota: 'fixas',
      parametros: periodo,
      texto: `Ver contas de ${escreverPeriodo(periodo)}`,
    };
  }
  if (cartaoId && mesReferencia) {
    const periodo = periodoDaData(mesReferencia);
    return {
      rota: 'faturas',
      parametros: { ...periodo, cartao: cartaoId },
      texto: `Ver fatura de ${escreverPeriodo(periodo)}`,
    };
  }
  return null;
}

/** RF-19: todos os alertas de hoje, na ordem e com o texto da API (D-46, D-59). */
@Component({
  selector: 'app-quadro-de-alertas',
  imports: [RouterLink],
  template: `
    <h2>Alertas</h2>
    @if (alertas.erro()) {
      <p class="aviso erro" role="alert">{{ alertas.erro() }}</p>
      <button
        class="botao"
        type="button"
        aria-label="Tentar de novo os alertas"
        (click)="alertas.carregar()"
      >
        Tentar de novo
      </button>
    } @else if (itens(); as lista) {
      <ul>
        @for (item of lista; track $index) {
          <li [class]="item.tipo">
            <strong class="etiqueta do-alerta">{{ item.rotulo }}</strong>
            <span>{{ item.mensagem }}</span>
            @if (item.destino; as destino) {
              <a [routerLink]="destino.rota" [queryParams]="destino.parametros">{{
                destino.texto
              }}</a>
            }
          </li>
        } @empty {
          <li>Nenhum alerta.</li>
        }
      </ul>
    } @else {
      <p>Carregando…</p>
    }
  `,
  styles: `
    :host {
      display: block;
      margin: 1rem 0 1.5rem;
    }

    ul {
      display: grid;
      gap: 0.5rem;
      margin: 0;
      padding: 0;
      list-style: none;
    }

    li {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.25rem 0.75rem;
      padding: 0.6rem 0.9rem;
      border-left: 4px solid var(--cor-do-alerta, var(--borda));
    }

    .etiqueta {
      margin-left: 0;
    }

    li a {
      align-content: center;
      min-height: var(--alvo);
    }
  `,
})
export class QuadroDeAlertas {
  protected readonly alertas = inject(AlertasAtuais);
  protected readonly itens = computed(() =>
    this.alertas.lista()?.map((alerta) => ({
      tipo: alerta.tipo,
      rotulo: ROTULO_DO_ALERTA[alerta.tipo],
      mensagem: alerta.mensagem,
      destino: acharDestino(alerta),
    })),
  );
}
