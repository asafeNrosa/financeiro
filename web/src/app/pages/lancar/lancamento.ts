import {
  Directive,
  ElementRef,
  afterRenderEffect,
  computed,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { Observable } from 'rxjs';
import { DATA_INVALIDA, lerData } from '../../core/datas';
import { Envio, ErrosPorCampo, lerMensagem } from '../../core/envio';
import { DINHEIRO_INVALIDO, INTEIRO_INVALIDO, lerDinheiro, lerInteiro } from '../../core/numeros';

/** Lê os campos digitados e guarda os que não dá para converter (D-55). */
export class Leitura {
  readonly erros: ErrosPorCampo = {};

  data(campo: string, texto: string): string | null {
    return this.ler(campo, lerData(texto), DATA_INVALIDA);
  }

  dinheiro(campo: string, texto: string): number | null {
    return this.ler(campo, lerDinheiro(texto), DINHEIRO_INVALIDO);
  }

  inteiro(campo: string, texto: string): number | null {
    return this.ler(campo, lerInteiro(texto), INTEIRO_INVALIDO);
  }

  private ler<T>(campo: string, lido: T | null | undefined, mensagem: string): T | null {
    if (lido === undefined) {
      this.erros[campo] = mensagem;
      return null;
    }
    return lido;
  }
}

/**
 * O que os quatro formulários de lançamento têm em comum: envio, confirmação e foco (D-56).
 * Com `original`, o formulário edita esse lançamento, em vez de criar outro (D-58).
 */
@Directive()
export abstract class Lancamento<T> {
  private readonly elemento = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

  /** Lançamento em edição. Na rota de lançar não vem nada. */
  readonly original = input<T | null>();
  /** Edição gravada, com o texto da confirmação. */
  readonly salvo = output<string>();
  readonly cancelado = output();
  protected readonly editando = computed(() => !!this.original());

  protected abstract readonly envio: Envio;
  /** Para a lista não deixar sair antes da resposta (D-64). */
  readonly gravando = computed(() => this.envio.enviando());
  protected readonly confirmacao = signal('');

  constructor() {
    // Com erro de campo, leva o foco ao primeiro; o aviso do topo (422) se foca sozinho.
    afterRenderEffect(() => {
      if (Object.keys(this.envio.erros()).length > 0 && !this.envio.mensagem()) {
        const campo = this.elemento.querySelector('app-campo .erro')?.closest('label');
        campo?.querySelector<HTMLElement>('input, select')?.focus();
      }
    });
  }

  /** Envia se tudo pôde ser lido; `aoLancar` limpa o formulário e devolve o texto da confirmação. */
  protected lancar<R>(
    leitura: Leitura,
    chamada: () => Observable<R>,
    aoLancar: (resposta: R) => string,
  ): void {
    if (this.envio.enviando()) {
      return;
    }
    this.confirmacao.set('');
    if (Object.keys(leitura.erros).length > 0) {
      this.envio.limpar();
      this.envio.erros.set(leitura.erros);
      return;
    }
    this.envio.enviar(chamada(), (resposta) => {
      const texto = aoLancar(resposta);
      if (this.editando()) {
        this.salvo.emit(texto);
        return;
      }
      this.confirmacao.set(texto);
      this.elemento.querySelector<HTMLElement>('input')?.focus();
    });
  }
}

/** Opções que vêm da API (categorias, cartões, cofrinhos), com a falha ao carregar. */
export class Opcoes<T> {
  readonly valor = signal<T | null>(null);
  readonly erro = signal('');

  constructor(private readonly buscar: () => Observable<T>) {}

  carregar(): void {
    this.erro.set('');
    this.buscar().subscribe({
      next: (valor) => this.valor.set(valor),
      error: (erro: unknown) => this.erro.set(lerMensagem(erro)),
    });
  }
}
