import { Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin, map } from 'rxjs';
import {
  COMPARTILHADO,
  CadastrosApi,
  Cofrinho,
  PESSOAS,
  nomeDaPessoa,
} from '../../../core/cadastros-api';
import { escreverData, hoje } from '../../../core/datas';
import { Envio } from '../../../core/envio';
import { FORMA, LancamentosApi, Saida, SaidaRequest, Serie } from '../../../core/lancamentos-api';
import { escreverReais } from '../../../core/numeros';
import { Campo } from '../../../shared/campo';
import { FocoInicial } from '../../../shared/foco-inicial';
import { Lancamento, Leitura, Opcoes } from '../lancamento';

/** Uma linha da lista de formas: a forma e, quando ela já define, a pessoa ou o cofrinho (RF-02). */
interface OpcaoDeForma {
  nome: string;
  forma: number;
  pessoa?: number;
  cofrinho?: Cofrinho;
}

type Repeticao = 'unica' | 'recorrente' | 'parcelada';

const porPessoa = (nome: string, forma: number): OpcaoDeForma[] =>
  PESSOAS.map((pessoa) => ({ nome: `${nome} ${pessoa.nome}`, forma, pessoa: pessoa.valor }));

const FORMAS: OpcaoDeForma[] = [
  ...porPessoa('PIX', FORMA.pix),
  ...porPessoa('Débito', FORMA.debito),
  { nome: 'Crédito', forma: FORMA.credito },
  ...porPessoa('VR', FORMA.vr),
  ...porPessoa('VT', FORMA.vt),
  { nome: 'Dinheiro', forma: FORMA.dinheiro },
  { nome: 'Boleto / Débito automático', forma: FORMA.boleto },
  { nome: 'A definir', forma: FORMA.aDefinir },
];

/** RF-06 a RF-08 e H-02: lançar saída única, recorrente ou parcelada (D-31, D-33, D-34). */
@Component({
  selector: 'app-lancar-saida',
  imports: [ReactiveFormsModule, RouterLink, Campo, FocoInicial],
  templateUrl: './lancar-saida.html',
})
export class LancarSaida extends Lancamento {
  private readonly lancamentos = inject(LancamentosApi);
  private readonly cadastros = inject(CadastrosApi);

  protected readonly pessoas = PESSOAS;
  protected readonly nomeDaPessoa = nomeDaPessoa;
  protected readonly formas = FORMAS;
  protected readonly opcoes = new Opcoes(() =>
    forkJoin({
      categorias: this.cadastros.listarCategoriasAtivas(),
      cartoes: this.cadastros
        .listarCartoes()
        .pipe(map((cartoes) => cartoes.filter((cartao) => cartao.ativo))),
      cofrinhos: this.cadastros
        .listarCofrinhos()
        .pipe(
          map((cofrinhos): OpcaoDeForma[] =>
            cofrinhos
              .filter((cofrinho) => cofrinho.ativo)
              .map((cofrinho) => ({ nome: cofrinho.nome, forma: FORMA.cofrinho, cofrinho })),
          ),
        ),
    }),
  );

  protected readonly envio = new Envio([
    'valor',
    'descricao',
    'categoriaId',
    'forma',
    'pessoa',
    'cofrinhoId',
    'cartaoId',
    'pessoaCofrinho',
    'data',
    'vencimento',
    'parcelas',
    'recorrencia.fim',
  ]);
  protected readonly form = new FormGroup({
    valor: new FormControl('', { nonNullable: true }),
    descricao: new FormControl('', { nonNullable: true }),
    categoriaId: new FormControl<number | null>(null),
    forma: new FormControl<OpcaoDeForma | null>(null),
    cartaoId: new FormControl<number | null>(null),
    pessoaCofrinho: new FormControl<number | null>(null),
    data: new FormControl(hoje(), { nonNullable: true }),
    repeticao: new FormControl<Repeticao>('unica', { nonNullable: true }),
    vencimento: new FormControl('', { nonNullable: true }),
    fim: new FormControl('', { nonNullable: true }),
    parcelas: new FormControl('', { nonNullable: true }),
  });

  protected get repeticao(): Repeticao {
    return this.form.controls.repeticao.value;
  }

  protected get ehCredito(): boolean {
    return this.form.controls.forma.value?.forma === FORMA.credito;
  }

  protected get ehCofrinhoCompartilhado(): boolean {
    return this.form.controls.forma.value?.cofrinho?.titular === COMPARTILHADO;
  }

  protected get rotuloDoValor(): string {
    return {
      unica: 'Valor (R$)',
      recorrente: 'Valor de cada mês (R$)',
      parcelada: 'Valor de cada parcela (R$)',
    }[this.repeticao];
  }

  /** D-33: só o dia do vencimento vale; no crédito, ele é o dia da compra, que define a fatura. */
  protected get ajudaDoVencimento(): string {
    return this.ehCredito
      ? 'dd/mm/aaaa. No crédito, use o dia da compra, e não o vencimento do cartão: é esse dia que define a fatura. O primeiro mês é o do campo Data.'
      : 'dd/mm/aaaa. Vale só o dia: cada mês é lançado nesse dia, e o primeiro mês é o do campo Data.';
  }

  protected salvar(): void {
    const leitura = new Leitura();
    const corpo = this.montarCorpo(leitura);
    this.lancar(
      leitura,
      () => this.lancamentos.lancarSaida(corpo),
      (resposta) => {
        const { forma, cartaoId, pessoaCofrinho } = this.form.getRawValue();
        this.form.reset({ data: escreverData(corpo.data!), forma, cartaoId, pessoaCofrinho });
        return 'saidas' in resposta ? this.descreverSerie(resposta) : this.descreverSaida(resposta);
      },
    );
  }

  /** Só entram os campos que estão na tela: a API recusa os que não valem para a forma (D-31). */
  private montarCorpo(leitura: Leitura): SaidaRequest {
    const digitado = this.form.getRawValue();
    const forma = digitado.forma;
    return {
      data: leitura.data('data', digitado.data),
      categoriaId: digitado.categoriaId,
      descricao: digitado.descricao,
      valor: leitura.dinheiro('valor', digitado.valor),
      forma: forma?.forma ?? null,
      ...(forma?.pessoa && { pessoa: forma.pessoa }),
      ...(forma?.cofrinho && { cofrinhoId: forma.cofrinho.id }),
      ...(this.ehCredito && { cartaoId: digitado.cartaoId }),
      ...(this.ehCofrinhoCompartilhado && { pessoaCofrinho: digitado.pessoaCofrinho }),
      ...(this.repeticao !== 'unica' && {
        vencimento: leitura.data('vencimento', digitado.vencimento),
      }),
      ...(this.repeticao === 'recorrente' && {
        recorrencia: { tipo: 'mensal', fim: leitura.data('recorrencia.fim', digitado.fim) },
      }),
      ...(this.repeticao === 'parcelada' && {
        parcelas: leitura.inteiro('parcelas', digitado.parcelas),
      }),
    };
  }

  private descreverSaida(saida: Saida): string {
    const fatura = saida.faturaVencimento
      ? ` A fatura vence em ${escreverData(saida.faturaVencimento)}.`
      : '';
    return `Saída lançada: ${saida.descricao}, ${escreverReais(saida.valor)}, em ${escreverData(saida.data)}.${fatura}`;
  }

  private descreverSerie({ descricao, valor, saidas }: Serie): string {
    const datas = saidas.map((saida) => escreverData(saida.data));
    const periodo = datas.length === 1 ? `em ${datas[0]}` : `de ${datas[0]} a ${datas.at(-1)}`;
    const primeiraFatura = saidas[0].faturaVencimento;
    const fatura = primeiraFatura
      ? ` A primeira fatura vence em ${escreverData(primeiraFatura)}.`
      : '';
    const quantos = datas.length === 1 ? '1 lançamento' : `${datas.length} lançamentos`;
    return `Série lançada: ${descricao}, ${quantos} de ${escreverReais(valor)}, ${periodo}.${fatura}`;
  }
}
