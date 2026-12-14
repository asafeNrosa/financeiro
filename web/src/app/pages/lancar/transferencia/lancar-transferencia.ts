import { Component, OnInit, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { PESSOAS, nomeDaPessoa } from '../../../core/cadastros-api';
import { escreverData, hoje } from '../../../core/datas';
import { Envio } from '../../../core/envio';
import { LancamentosApi, Transferencia } from '../../../core/lancamentos-api';
import { escreverDinheiro, escreverReais } from '../../../core/numeros';
import { Campo } from '../../../shared/campo';
import { FocoInicial } from '../../../shared/foco-inicial';
import { Lancamento, Leitura } from '../lancamento';

const [ARI, ASAFE] = PESSOAS;

/** RF-11: transferir dinheiro entre as contas de Ari e Asafe (D-40). */
@Component({
  selector: 'app-lancar-transferencia',
  imports: [ReactiveFormsModule, Campo, FocoInicial],
  templateUrl: './lancar-transferencia.html',
})
export class LancarTransferencia extends Lancamento<Transferencia> implements OnInit {
  private readonly lancamentos = inject(LancamentosApi);

  protected readonly sentidos = [
    { nome: 'Ari para Asafe', origem: ARI.valor, destino: ASAFE.valor },
    { nome: 'Asafe para Ari', origem: ASAFE.valor, destino: ARI.valor },
  ];
  protected readonly envio = new Envio(['valor', 'origem', 'destino', 'descricao', 'data']);
  protected readonly form = new FormGroup({
    valor: new FormControl('', { nonNullable: true }),
    sentido: new FormControl<(typeof this.sentidos)[number] | null>(null),
    descricao: new FormControl('', { nonNullable: true }),
    data: new FormControl(hoje(), { nonNullable: true }),
  });

  ngOnInit(): void {
    const original = this.original();
    if (original) {
      this.form.setValue({
        valor: escreverDinheiro(original.valor),
        sentido: this.sentidos.find(({ origem }) => origem === original.origem) ?? null,
        descricao: original.descricao,
        data: escreverData(original.data),
      });
    }
  }

  protected salvar(): void {
    const original = this.original();
    const leitura = new Leitura();
    const digitado = this.form.getRawValue();
    const corpo = {
      data: leitura.data('data', digitado.data),
      valor: leitura.dinheiro('valor', digitado.valor),
      descricao: digitado.descricao,
      origem: digitado.sentido?.origem ?? null,
      destino: digitado.sentido?.destino ?? null,
    };
    this.lancar(
      leitura,
      () =>
        original
          ? this.lancamentos.editarTransferencia(original.id, corpo)
          : this.lancamentos.transferir(corpo),
      (feita) => {
        this.form.reset({ data: escreverData(corpo.data!) });
        return `Transferência ${original ? 'salva' : 'lançada'}: ${feita.descricao}, ${escreverReais(feita.valor)} de ${nomeDaPessoa(feita.origem)} para ${nomeDaPessoa(feita.destino)}, em ${escreverData(feita.data)}.`;
      },
    );
  }
}
