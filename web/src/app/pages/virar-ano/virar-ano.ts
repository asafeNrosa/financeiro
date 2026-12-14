import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { AnosApi, ViradaDeAno } from '../../core/anos-api';
import { escreverData } from '../../core/datas';
import { Envio } from '../../core/envio';
import { INTEIRO_INVALIDO, lerInteiro } from '../../core/numeros';
import { Campo } from '../../shared/campo';
import { Confirmacao } from '../../shared/confirmacao';
import { AvisoDeEspera, TelaQueGrava } from '../../shared/espera-da-gravacao';
import { FocoInicial } from '../../shared/foco-inicial';

/** RF-20 e RN-18: estende as contas recorrentes ao ano novo, depois de confirmar (D-63). */
@Component({
  selector: 'app-virar-ano',
  imports: [AvisoDeEspera, Campo, Confirmacao, FocoInicial, ReactiveFormsModule],
  templateUrl: './virar-ano.html',
})
export class VirarAno extends TelaQueGrava {
  private readonly api = inject(AnosApi);

  protected readonly form = new FormGroup({ ano: new FormControl('', { nonNullable: true }) });
  protected readonly erroDoAno = signal('');
  /** Ano que espera a confirmação. */
  protected readonly confirmando = signal<number | null>(null);
  protected readonly envio = new Envio();
  override readonly gravando = this.envio.enviando;
  protected readonly resultado = signal<ViradaDeAno | null>(null);
  protected readonly escreverData = escreverData;

  protected pedirConfirmacao(): void {
    if (this.confirmando() !== null) {
      return; // Enter no campo travado
    }
    const ano = lerInteiro(this.form.getRawValue().ano);
    if (ano === null || ano === undefined) {
      // O ano faz parte do endereço: sem ele, a API não teria como responder.
      this.erroDoAno.set(ano === null ? 'Informe o ano de destino.' : INTEIRO_INVALIDO);
      return;
    }
    this.erroDoAno.set('');
    this.resultado.set(null);
    this.envio.limpar();
    this.confirmando.set(ano);
  }

  protected virar(ano: number): void {
    this.envio.enviar(this.api.virar(ano), (resultado) => {
      this.confirmando.set(null);
      this.resultado.set(resultado);
    });
  }
}
