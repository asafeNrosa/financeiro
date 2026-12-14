import { Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { CadastrosApi, Cartao, PESSOAS } from '../../../core/cadastros-api';
import { Envio } from '../../../core/envio';
import { INTEIRO_INVALIDO, lerInteiro } from '../../../core/numeros';
import { Campo } from '../../../shared/campo';
import { FocoInicial } from '../../../shared/foco-inicial';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { ListaDeCadastro } from '../lista-de-cadastro';

/** RF-05 e H-15: criar e editar cartões, com os dias de fechamento e vencimento (D-28). */
@Component({
  selector: 'app-cartoes',
  imports: [ReactiveFormsModule, AvisosDaLista, Campo, FocoInicial],
  templateUrl: './cartoes.html',
})
export class Cartoes extends ListaDeCadastro<Cartao> {
  private readonly api = inject(CadastrosApi);

  protected readonly pessoas = PESSOAS;
  protected readonly envio = new Envio(['nome', 'pessoa', 'diaFechamento', 'diaVencimento']);
  protected readonly form = new FormGroup({
    nome: new FormControl('', { nonNullable: true }),
    pessoa: new FormControl<number | null>(null),
    diaFechamento: new FormControl('', { nonNullable: true }),
    diaVencimento: new FormControl('', { nonNullable: true }),
  });

  protected listar() {
    return this.api.listarCartoes();
  }

  protected nomeDaPessoa(pessoa: number): string {
    return PESSOAS.find((opcao) => opcao.valor === pessoa)?.nome ?? '';
  }

  protected preencher(cartao: Cartao | null): void {
    this.form.setValue({
      nome: cartao?.nome ?? '',
      pessoa: cartao?.pessoa ?? null,
      diaFechamento: cartao?.diaFechamento?.toString() ?? '',
      diaVencimento: cartao?.diaVencimento?.toString() ?? '',
    });
  }

  protected salvar(): void {
    const { nome, pessoa, ...dias } = this.form.getRawValue();
    const diaFechamento = lerInteiro(dias.diaFechamento);
    const diaVencimento = lerInteiro(dias.diaVencimento);
    if (diaFechamento === undefined || diaVencimento === undefined) {
      this.envio.limpar();
      this.envio.erros.set({
        ...(diaFechamento === undefined && { diaFechamento: INTEIRO_INVALIDO }),
        ...(diaVencimento === undefined && { diaVencimento: INTEIRO_INVALIDO }),
      });
      return;
    }

    const corpo = { nome, pessoa, diaFechamento, diaVencimento };
    const editando = this.editando();
    const chamada = editando
      ? this.api.editarCartao(editando.id, corpo)
      : this.api.criarCartao(corpo);
    this.envio.enviar(chamada, (salvo) => this.concluir(`Cartão "${salvo.nome}" salvo.`));
  }
}
