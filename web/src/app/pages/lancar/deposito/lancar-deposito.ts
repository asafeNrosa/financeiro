import { Component, OnInit, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { map, tap } from 'rxjs';
import {
  COMPARTILHADO,
  CadastrosApi,
  Cofrinho,
  PESSOAS,
  nomeDaPessoa,
} from '../../../core/cadastros-api';
import { escreverData, hoje } from '../../../core/datas';
import { Envio } from '../../../core/envio';
import { Deposito, LancamentosApi } from '../../../core/lancamentos-api';
import { escreverDinheiro, escreverReais } from '../../../core/numeros';
import { Campo } from '../../../shared/campo';
import { FocoInicial } from '../../../shared/foco-inicial';
import { Lancamento, Leitura, Opcoes } from '../lancamento';

/** RF-10 e RN-20: depositar em um cofrinho, tirando o dinheiro de uma conta (D-38). */
@Component({
  selector: 'app-lancar-deposito',
  imports: [ReactiveFormsModule, Campo, FocoInicial],
  templateUrl: './lancar-deposito.html',
})
export class LancarDeposito extends Lancamento<Deposito> implements OnInit {
  private readonly lancamentos = inject(LancamentosApi);
  private readonly cadastros = inject(CadastrosApi);

  protected readonly pessoas = PESSOAS;
  protected readonly compartilhado = COMPARTILHADO;
  protected readonly nomeDaPessoa = nomeDaPessoa;
  protected readonly cofrinhos = new Opcoes(() => {
    const original = this.original();
    return this.cadastros.listarCofrinhos().pipe(
      map((lista) => lista.filter(({ id, ativo }) => ativo || id === original?.cofrinhoId)),
      tap((lista) => original && this.preencher(original, lista)),
    );
  });

  protected readonly envio = new Envio(['valor', 'contaOrigem', 'data']);
  protected readonly form = new FormGroup({
    valor: new FormControl('', { nonNullable: true }),
    cofrinho: new FormControl<Cofrinho | null>(null),
    contaOrigem: new FormControl<number | null>(null),
    data: new FormControl(hoje(), { nonNullable: true }),
  });

  ngOnInit(): void {
    this.cofrinhos.carregar();
  }

  protected salvar(): void {
    const original = this.original();
    const leitura = new Leitura();
    const digitado = this.form.getRawValue();
    const cofrinho = digitado.cofrinho;
    const corpo = {
      data: leitura.data('data', digitado.data),
      valor: leitura.dinheiro('valor', digitado.valor),
      // No cofrinho individual, a conta é a do titular, e quem resolve é a API (D-38).
      contaOrigem: cofrinho?.titular === COMPARTILHADO ? digitado.contaOrigem : null,
    };
    if (!cofrinho) {
      leitura.erros['cofrinho'] = 'Escolha o cofrinho.';
    }
    this.lancar(
      leitura,
      () =>
        original
          ? this.lancamentos.editarDeposito(original.id, corpo)
          : this.lancamentos.depositar(cofrinho!.id, corpo),
      (deposito) => {
        this.form.reset({ data: escreverData(corpo.data!) });
        return `Depósito ${original ? 'salvo' : 'lançado'}: ${escreverReais(deposito.valor)} da conta de ${nomeDaPessoa(deposito.contaOrigem)} para "${cofrinho!.nome}", em ${escreverData(deposito.data)}.`;
      },
    );
  }

  private preencher(deposito: Deposito, cofrinhos: Cofrinho[]): void {
    this.form.setValue({
      valor: escreverDinheiro(deposito.valor),
      cofrinho: cofrinhos.find(({ id }) => id === deposito.cofrinhoId) ?? null,
      contaOrigem: deposito.contaOrigem,
      data: escreverData(deposito.data),
    });
  }
}
