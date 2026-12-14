import { Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { PESSOAS, nomeDaPessoa } from '../../../core/cadastros-api';
import { escreverData, hoje } from '../../../core/datas';
import { Envio } from '../../../core/envio';
import { LancamentosApi, TIPOS_DE_ENTRADA } from '../../../core/lancamentos-api';
import { escreverReais } from '../../../core/numeros';
import { Campo } from '../../../shared/campo';
import { FocoInicial } from '../../../shared/foco-inicial';
import { Lancamento, Leitura } from '../lancamento';

/** RF-09: lançar entrada na conta de uma pessoa (D-30). */
@Component({
  selector: 'app-lancar-entrada',
  imports: [ReactiveFormsModule, Campo, FocoInicial],
  templateUrl: './lancar-entrada.html',
})
export class LancarEntrada extends Lancamento {
  private readonly lancamentos = inject(LancamentosApi);

  protected readonly pessoas = PESSOAS;
  protected readonly tipos = TIPOS_DE_ENTRADA;
  protected readonly envio = new Envio(['valor', 'tipo', 'pessoa', 'descricao', 'data']);
  protected readonly form = new FormGroup({
    valor: new FormControl('', { nonNullable: true }),
    tipo: new FormControl<number | null>(null),
    pessoa: new FormControl<number | null>(null),
    descricao: new FormControl('', { nonNullable: true }),
    data: new FormControl(hoje(), { nonNullable: true }),
  });

  protected salvar(): void {
    const leitura = new Leitura();
    const digitado = this.form.getRawValue();
    const corpo = {
      ...digitado,
      data: leitura.data('data', digitado.data),
      valor: leitura.dinheiro('valor', digitado.valor),
    };
    this.lancar(
      leitura,
      () => this.lancamentos.lancarEntrada(corpo),
      (entrada) => {
        this.form.reset({ data: escreverData(corpo.data!), pessoa: digitado.pessoa });
        const tipo = TIPOS_DE_ENTRADA.find((opcao) => opcao.valor === entrada.tipo)?.nome;
        return `Entrada lançada: ${tipo}, ${escreverReais(entrada.valor)} na conta de ${nomeDaPessoa(entrada.pessoa)}, em ${escreverData(entrada.data)}.`;
      },
    );
  }
}
