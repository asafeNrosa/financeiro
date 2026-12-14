import { Directive, computed, effect, input, untracked } from '@angular/core';
import { Observable } from 'rxjs';
import { escreverPeriodo, lerPeriodo } from '../../core/periodo';
import { ListaEditavel } from '../../shared/lista-editavel';

/** Lançamentos de um tipo no mês do endereço (D-58). */
@Directive()
export abstract class ListaDoMes<T extends { id: number }> extends ListaEditavel<T> {
  /** `ano` e `mes` do endereço. */
  readonly ano = input<string>();
  readonly mes = input<string>();
  protected readonly periodo = computed(() => lerPeriodo(this.ano(), this.mes()));
  protected readonly nomeDoMes = computed(() => escreverPeriodo(this.periodo()));

  constructor() {
    super();
    effect(() => {
      this.periodo();
      untracked(() => this.abrirMes());
    });
  }

  /** A carga vem do mês, e não da abertura da tela. */
  override ngOnInit(): void {}

  protected excluirItem(chamada: Observable<void>, confirmacao: string): void {
    this.envioDaAcao.enviar(chamada, () => this.concluir(confirmacao));
  }

  private abrirMes(): void {
    this.formularioAberto.set(false);
    this.confirmando.set(null);
    this.sucesso.set('');
    this.itens.set(null);
    this.carregar();
  }
}
