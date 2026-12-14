import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { CadastrosApi, Configuracao } from '../../../core/cadastros-api';
import { Envio, ErrosPorCampo, lerMensagem } from '../../../core/envio';
import {
  DINHEIRO_INVALIDO,
  INTEIRO_INVALIDO,
  escreverDinheiro,
  lerDinheiro,
  lerInteiro,
} from '../../../core/numeros';
import { Campo } from '../../../shared/campo';

/** RF-04 e RN-21: ano inicial e saldo inicial das contas (D-26). */
@Component({
  selector: 'app-saldo-inicial',
  imports: [ReactiveFormsModule, Campo],
  templateUrl: './saldo-inicial.html',
})
export class SaldoInicial {
  private readonly api = inject(CadastrosApi);

  protected readonly situacao = signal<'carregando' | 'nao-informado' | 'informado' | 'erro'>(
    'carregando',
  );
  protected readonly erroAoCarregar = signal('');
  protected readonly sucesso = signal('');
  protected readonly envio = new Envio([
    'anoInicial',
    'saldoInicialContaAri',
    'saldoInicialContaAsafe',
  ]);
  /** Para a tela não deixar sair antes da resposta (D-66). */
  readonly gravando = this.envio.enviando;
  protected readonly form = new FormGroup({
    anoInicial: new FormControl('', { nonNullable: true }),
    saldoInicialContaAri: new FormControl('', { nonNullable: true }),
    saldoInicialContaAsafe: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    this.carregar();
  }

  protected carregar(): void {
    this.situacao.set('carregando');
    this.api.obterConfiguracao().subscribe({
      next: (configuracao) => this.preencher(configuracao),
      error: (erro: unknown) => {
        // D-26: 404 aqui quer dizer que o saldo inicial ainda não foi informado.
        if (erro instanceof HttpErrorResponse && erro.status === 404) {
          this.situacao.set('nao-informado');
          return;
        }
        this.erroAoCarregar.set(lerMensagem(erro));
        this.situacao.set('erro');
      },
    });
  }

  protected salvar(): void {
    this.sucesso.set('');
    const digitado = this.form.getRawValue();
    const anoInicial = lerInteiro(digitado.anoInicial);
    const saldoInicialContaAri = lerDinheiro(digitado.saldoInicialContaAri);
    const saldoInicialContaAsafe = lerDinheiro(digitado.saldoInicialContaAsafe);
    if (
      anoInicial === undefined ||
      saldoInicialContaAri === undefined ||
      saldoInicialContaAsafe === undefined
    ) {
      const erros: ErrosPorCampo = {
        ...(anoInicial === undefined && { anoInicial: INTEIRO_INVALIDO }),
        ...(saldoInicialContaAri === undefined && { saldoInicialContaAri: DINHEIRO_INVALIDO }),
        ...(saldoInicialContaAsafe === undefined && { saldoInicialContaAsafe: DINHEIRO_INVALIDO }),
      };
      this.envio.limpar();
      this.envio.erros.set(erros);
      return;
    }

    this.envio.enviar(
      this.api.informarConfiguracao({ anoInicial, saldoInicialContaAri, saldoInicialContaAsafe }),
      (configuracao) => {
        this.preencher(configuracao);
        this.sucesso.set('Saldo inicial salvo.');
      },
    );
  }

  private preencher(configuracao: Configuracao): void {
    this.form.setValue({
      anoInicial: configuracao.anoInicial.toString(),
      saldoInicialContaAri: escreverDinheiro(configuracao.saldoInicialContaAri),
      saldoInicialContaAsafe: escreverDinheiro(configuracao.saldoInicialContaAsafe),
    });
    this.situacao.set('informado');
  }
}
