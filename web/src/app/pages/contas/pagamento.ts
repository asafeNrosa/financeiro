import { Component, ElementRef, afterRenderEffect, input, output, viewChild } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { DATA_INVALIDA, hoje, lerData } from '../../core/datas';
import { Envio } from '../../core/envio';
import { Campo } from '../../shared/campo';
import { FocoInicial } from '../../shared/foco-inicial';

/** Confirma o pagamento de uma conta ou fatura com a data dele (RF-08, D-36, D-41, D-59). */
@Component({
  selector: 'app-pagamento',
  imports: [Campo, FocoInicial, ReactiveFormsModule],
  template: `
    <form class="formulario" [formGroup]="form" (ngSubmit)="enviar()">
      @if (envio().mensagem()) {
        <p class="aviso erro" role="alert" tabindex="-1" appFocoInicial>{{ envio().mensagem() }}</p>
      }
      <p>{{ pergunta() }}</p>
      <app-campo rotulo="Data do pagamento" [erro]="envio().erros()['dataPagamento']">
        <input
          formControlName="data"
          inputmode="numeric"
          autocomplete="off"
          appFocoInicial
          #campo
        />
      </app-campo>
      <div class="acoes">
        <button class="botao" type="submit" [disabled]="envio().enviando()">
          Confirmar pagamento
        </button>
        <button
          class="botao secundario"
          type="button"
          [disabled]="envio().enviando()"
          (click)="cancelar.emit()"
        >
          Cancelar
        </button>
      </div>
    </form>
  `,
  styles: `
    .formulario,
    p {
      margin: 0;
    }
  `,
})
export class Pagamento {
  readonly pergunta = input.required<string>();
  /** Precisa conhecer o campo `dataPagamento`, para o erro 400 aparecer nele. */
  readonly envio = input.required<Envio>();
  /** Data em aaaa-MM-dd; em branco vai nula, e quem recusa é a API (D-55). */
  readonly confirmar = output<string | null>();
  readonly cancelar = output();

  private readonly campo = viewChild.required<ElementRef<HTMLInputElement>>('campo');
  protected readonly form = new FormGroup({
    data: new FormControl(hoje(), { nonNullable: true }),
  });

  constructor() {
    afterRenderEffect(() => {
      if (this.envio().erros()['dataPagamento']) {
        this.campo().nativeElement.focus();
      }
    });
  }

  protected enviar(): void {
    const data = lerData(this.form.getRawValue().data);
    if (data === undefined) {
      this.envio().limpar();
      this.envio().erros.set({ dataPagamento: DATA_INVALIDA });
      return;
    }
    this.confirmar.emit(data);
  }
}
