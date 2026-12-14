import { Component, OnInit, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin, map, tap } from 'rxjs';
import { COMPARTILHADO, CadastrosApi, PESSOAS, nomeDaPessoa } from '../../../core/cadastros-api';
import { escreverData, hoje } from '../../../core/datas';
import { Envio } from '../../../core/envio';
import { FORMAS, OpcaoDeForma, acharForma, formaDoCofrinho } from '../../../core/formas';
import {
  Escopo,
  FORMA,
  LancamentosApi,
  Saida,
  SaidaRequest,
  Serie,
} from '../../../core/lancamentos-api';
import { escreverDinheiro, escreverReais } from '../../../core/numeros';
import { Campo } from '../../../shared/campo';
import { FocoInicial } from '../../../shared/foco-inicial';
import { Lancamento, Leitura, Opcoes } from '../lancamento';

type Repeticao = 'unica' | 'recorrente' | 'parcelada';

/**
 * RF-06 a RF-08 e H-02: lançar saída única, recorrente ou parcelada (D-31, D-33, D-34).
 * RF-12: com `original`, editar a saída (D-35, D-58).
 */
@Component({
  selector: 'app-lancar-saida',
  imports: [ReactiveFormsModule, RouterLink, Campo, FocoInicial],
  templateUrl: './lancar-saida.html',
})
export class LancarSaida extends Lancamento<Saida> implements OnInit {
  private readonly lancamentos = inject(LancamentosApi);
  private readonly cadastros = inject(CadastrosApi);

  protected readonly pessoas = PESSOAS;
  protected readonly nomeDaPessoa = nomeDaPessoa;
  protected readonly formas = FORMAS;
  /** Só o que está ativo, e mais o que a saída em edição já usa (D-35). */
  protected readonly opcoes = new Opcoes(() => {
    const original = this.original();
    return forkJoin({
      categorias: original
        ? this.cadastros
            .listarCategorias()
            .pipe(
              map((lista) => lista.filter(({ id, ativa }) => ativa || id === original.categoriaId)),
            )
        : this.cadastros.listarCategoriasAtivas(),
      cartoes: this.cadastros
        .listarCartoes()
        .pipe(map((lista) => lista.filter(({ id, ativo }) => ativo || id === original?.cartaoId))),
      cofrinhos: this.cadastros
        .listarCofrinhos()
        .pipe(
          map((lista) =>
            lista
              .filter(({ id, ativo }) => ativo || id === original?.cofrinhoId)
              .map(formaDoCofrinho),
          ),
        ),
    }).pipe(tap(({ cofrinhos }) => original && this.preencher(original, cofrinhos)));
  });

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
    escopo: new FormControl<Escopo>('somente-esta', { nonNullable: true }),
  });

  ngOnInit(): void {
    this.opcoes.carregar();
  }

  /** A data e o vencimento da saída de série não mudam na edição (D-35). */
  protected get editaSerie(): boolean {
    return !!this.original()?.serieId;
  }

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

  /** D-57: na série no crédito, o vencimento é do cartão, e a tela não pergunta. */
  protected get pedeVencimento(): boolean {
    return this.repeticao !== 'unica' && !this.ehCredito;
  }

  protected salvar(): void {
    const leitura = new Leitura();
    const corpo = this.montarCorpo(leitura);
    const original = this.original();
    const escopo = this.editaSerie ? this.form.controls.escopo.value : undefined;
    if (original) {
      this.lancar(
        leitura,
        () => this.lancamentos.editarSaida(original.id, corpo, escopo),
        (saida) =>
          this.descreverSaida(saida) +
          (escopo === 'esta-e-proximas' ? ' As próximas da série também mudaram.' : ''),
      );
      return;
    }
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
    const data = leitura.data('data', digitado.data);
    return {
      data,
      categoriaId: digitado.categoriaId,
      descricao: digitado.descricao,
      valor: leitura.dinheiro('valor', digitado.valor),
      forma: forma?.forma ?? null,
      ...(forma?.pessoa && { pessoa: forma.pessoa }),
      ...(forma?.cofrinho && { cofrinhoId: forma.cofrinho.id }),
      ...(this.ehCredito && { cartaoId: digitado.cartaoId }),
      ...(this.ehCofrinhoCompartilhado && { pessoaCofrinho: digitado.pessoaCofrinho }),
      ...(this.repeticao !== 'unica' && {
        // D-33 e D-57: a API usa o dia do vencimento como dia da compra, que define a fatura.
        vencimento: this.pedeVencimento ? leitura.data('vencimento', digitado.vencimento) : data,
      }),
      // D-58: a tela não mostra o vencimento gravado, mas o reenvia para a edição não apagá-lo.
      ...(this.original()?.vencimento && { vencimento: this.original()!.vencimento }),
      ...(this.repeticao === 'recorrente' && {
        recorrencia: { tipo: 'mensal', fim: leitura.data('recorrencia.fim', digitado.fim) },
      }),
      ...(this.repeticao === 'parcelada' && {
        parcelas: leitura.inteiro('parcelas', digitado.parcelas),
      }),
    };
  }

  private preencher(saida: Saida, cofrinhos: OpcaoDeForma[]): void {
    this.form.patchValue({
      valor: escreverDinheiro(saida.valor),
      descricao: saida.descricao,
      categoriaId: saida.categoriaId,
      forma: acharForma(saida, cofrinhos),
      cartaoId: saida.cartaoId,
      pessoaCofrinho: saida.pessoaCofrinho,
      data: escreverData(saida.data),
    });
  }

  private descreverSaida(saida: Saida): string {
    const fatura = saida.faturaVencimento
      ? ` A fatura vence em ${escreverData(saida.faturaVencimento)}.`
      : '';
    return `Saída ${this.editando() ? 'salva' : 'lançada'}: ${saida.descricao}, ${escreverReais(saida.valor)}, em ${escreverData(saida.data)}.${fatura}`;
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
