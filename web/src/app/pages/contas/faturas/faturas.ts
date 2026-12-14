import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Subscription, forkJoin } from 'rxjs';
import { CadastrosApi, Cartao, nomeDaPessoa } from '../../../core/cadastros-api';
import { ContasApi, Fatura, ROTULO_DO_ALERTA } from '../../../core/contas-api';
import { escreverData } from '../../../core/datas';
import { Envio, lerMensagem } from '../../../core/envio';
import { escreverReais } from '../../../core/numeros';
import { escreverPeriodo, lerPeriodo } from '../../../core/periodo';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { Campo } from '../../../shared/campo';
import { Opcoes } from '../../lancar/lancamento';
import { AlertasAtuais } from '../alertas-atuais';
import { Pagamento } from '../pagamento';

/** RF-18 e PA-12: fatura de um cartão no mês do endereço (D-41, D-59). */
@Component({
  selector: 'app-faturas',
  imports: [AvisosDaLista, Campo, Pagamento, RouterLink],
  templateUrl: './faturas.html',
  styles: `
    app-campo {
      display: block;
      max-width: 20rem;
      margin-bottom: 1.5rem;
    }

    dl {
      display: flex;
      flex-wrap: wrap;
      gap: 1rem 2.5rem;
      margin: 0 0 1rem;
    }

    dt {
      color: var(--texto-suave);
    }

    dd {
      margin: 0;
      font-weight: 600;
    }

    .resumo {
      margin-bottom: 1rem;
      border-left: 4px solid var(--cor-do-alerta, var(--borda));
    }
  `,
})
export class Faturas {
  private readonly api = inject(ContasApi);
  private readonly cadastros = inject(CadastrosApi);
  private readonly router = inject(Router);
  private readonly alertas = inject(AlertasAtuais);
  private consulta?: Subscription;

  /** `ano`, `mes` e `cartao` do endereço. */
  readonly ano = input<string>();
  readonly mes = input<string>();
  readonly cartao = input<string>();

  protected readonly periodo = computed(() => lerPeriodo(this.ano(), this.mes()));
  protected readonly nomeDoMes = computed(() => escreverPeriodo(this.periodo()));
  protected readonly opcoes = new Opcoes(() =>
    forkJoin({
      cartoes: this.cadastros.listarCartoes(),
      categorias: this.cadastros.listarCategorias(),
    }),
  );
  protected readonly escolhido = computed<Cartao | null>(() => {
    const cartoes = this.opcoes.valor()?.cartoes ?? [];
    return (
      cartoes.find(({ id }) => `${id}` === this.cartao()) ??
      cartoes.find(({ ativo }) => ativo) ??
      cartoes[0] ??
      null
    );
  });

  /** Nula: mês sem compras. Indefinida: ainda sem resposta. */
  protected readonly fatura = signal<Fatura | null | undefined>(undefined);
  protected readonly erro = signal('');
  protected readonly sucesso = signal('');
  protected readonly pagando = signal(false);
  protected readonly envio = new Envio(['dataPagamento']);
  /** Para a tela não deixar sair antes da resposta (D-66). */
  readonly gravando = this.envio.enviando;
  protected readonly alerta = computed(() => {
    const fatura = this.fatura();
    return fatura ? this.alertas.daFatura(fatura.cartaoId, fatura.mesReferencia) : undefined;
  });

  protected readonly ROTULO_DO_ALERTA = ROTULO_DO_ALERTA;
  protected readonly escreverData = escreverData;
  protected readonly escreverReais = escreverReais;
  protected readonly nomeDaPessoa = nomeDaPessoa;

  constructor() {
    this.opcoes.carregar();
    effect(() => {
      this.periodo();
      if (this.escolhido()) {
        untracked(() => this.abrir());
      }
    });
  }

  /** Troca que a tela recusou (D-66) volta ao cartão que está nela. */
  protected async escolherCartao(campo: HTMLSelectElement): Promise<void> {
    const queryParams = { cartao: campo.value };
    if (!(await this.router.navigate([], { queryParams, queryParamsHandling: 'merge' }))) {
      campo.value = `${this.escolhido()!.id}`;
    }
  }

  protected nomeDaCategoria(id: number): string {
    return this.opcoes.valor()?.categorias.find((categoria) => categoria.id === id)?.nome ?? '—';
  }

  /** Uma consulta nova cancela a anterior, como nas outras listas. */
  protected carregar(): void {
    const cartao = this.escolhido();
    if (!cartao) {
      return;
    }
    this.consulta?.unsubscribe();
    this.erro.set('');
    this.consulta = this.api.listarFaturas(cartao.id, this.periodo()).subscribe({
      next: ([fatura]) => this.fatura.set(fatura ?? null),
      error: (erro: unknown) => this.erro.set(lerMensagem(erro)),
    });
  }

  protected pedirPagamento(): void {
    this.sucesso.set('');
    this.envio.limpar();
    this.pagando.set(true);
  }

  protected pagar(fatura: Fatura, dataPagamento: string | null): void {
    const nome = `${this.nomeDoMes()} do cartão "${this.escolhido()?.nome}"`;
    this.envio.enviar(this.api.pagarFatura(fatura, dataPagamento), (paga) => {
      const data = paga.dataPagamento ? ` em ${escreverData(paga.dataPagamento)}` : '';
      this.pagando.set(false);
      this.sucesso.set(`Fatura de ${nome} marcada como paga${data}. O saldo não mudou.`);
      this.carregar();
      this.alertas.carregar();
    });
  }

  private abrir(): void {
    this.pagando.set(false);
    this.sucesso.set('');
    this.fatura.set(undefined);
    this.carregar();
  }
}
