import { CurrencyPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { CadastrosApi, Cofrinho, TITULARES } from '../../../core/cadastros-api';
import { Envio } from '../../../core/envio';
import { DINHEIRO_INVALIDO, escreverDinheiro, lerDinheiro } from '../../../core/numeros';
import { Campo } from '../../../shared/campo';
import { Confirmacao } from '../../../shared/confirmacao';
import { FocoInicial } from '../../../shared/foco-inicial';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { ListaDeCadastro } from '../lista-de-cadastro';
import { SaldoDoCofrinho } from './saldo-do-cofrinho';

/** RF-03 e B-04: criar, editar, desativar, reativar e excluir cofrinhos. O saldo inicial só se informa ao criar (D-27). */
@Component({
  selector: 'app-cofrinhos',
  imports: [
    ReactiveFormsModule,
    CurrencyPipe,
    AvisosDaLista,
    Campo,
    Confirmacao,
    FocoInicial,
    SaldoDoCofrinho,
  ],
  templateUrl: './cofrinhos.html',
})
export class Cofrinhos extends ListaDeCadastro<Cofrinho> {
  private readonly api = inject(CadastrosApi);

  protected readonly titulares = TITULARES;
  protected readonly envio = new Envio(['nome', 'titular', 'objetivo', 'saldoInicial', 'meta']);
  protected readonly form = new FormGroup({
    nome: new FormControl('', { nonNullable: true }),
    titular: new FormControl<number | null>(null),
    objetivo: new FormControl('', { nonNullable: true }),
    saldoInicial: new FormControl('', { nonNullable: true }),
    meta: new FormControl('', { nonNullable: true }),
  });

  protected listar() {
    return this.api.listarCofrinhos();
  }

  protected nomeDoTitular(titular: number): string {
    return TITULARES.find((opcao) => opcao.valor === titular)?.nome ?? '';
  }

  protected preencher(cofrinho: Cofrinho | null): void {
    this.form.setValue({
      nome: cofrinho?.nome ?? '',
      titular: cofrinho?.titular ?? null,
      objetivo: cofrinho?.objetivo ?? '',
      saldoInicial: '',
      meta: cofrinho ? escreverDinheiro(cofrinho.meta) : '',
    });
  }

  protected salvar(): void {
    const { saldoInicial: saldoDigitado, meta: metaDigitada, ...textos } = this.form.getRawValue();
    const saldoInicial = lerDinheiro(saldoDigitado);
    const meta = lerDinheiro(metaDigitada);
    if (saldoInicial === undefined || meta === undefined) {
      this.envio.limpar();
      this.envio.erros.set({
        ...(saldoInicial === undefined && { saldoInicial: DINHEIRO_INVALIDO }),
        ...(meta === undefined && { meta: DINHEIRO_INVALIDO }),
      });
      return;
    }

    const editando = this.editando();
    const chamada = editando
      ? this.api.editarCofrinho(editando.id, { ...textos, meta })
      : this.api.criarCofrinho({ ...textos, saldoInicial, meta });
    this.envio.enviar(chamada, (salvo) => this.concluir(`Cofrinho "${salvo.nome}" salvo.`));
  }

  protected desativar(cofrinho: Cofrinho): void {
    this.envioDaAcao.enviar(this.api.desativarCofrinho(cofrinho.id), () =>
      this.concluir(`Cofrinho "${cofrinho.nome}" desativado.`),
    );
  }

  protected reativar(cofrinho: Cofrinho): void {
    this.enviarReativacao(
      cofrinho.id,
      this.api.reativarCofrinho(cofrinho.id),
      `Cofrinho "${cofrinho.nome}" reativado.`,
    );
  }

  protected excluir(cofrinho: Cofrinho): void {
    this.envioDaAcao.enviar(this.api.excluirCofrinho(cofrinho.id), () =>
      this.concluir(`Cofrinho "${cofrinho.nome}" excluído.`),
    );
  }
}
