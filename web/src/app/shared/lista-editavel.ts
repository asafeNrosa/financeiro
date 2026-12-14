import { Directive, OnInit, computed, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { Envio, lerMensagem } from '../core/envio';

export type AcaoDaLista = 'desativar' | 'reativar' | 'excluir' | 'pagar';

/** Lista da API com formulário acima dela e confirmação na própria linha (D-55, D-58). */
@Directive()
export abstract class ListaEditavel<T extends { id: number }> implements OnInit {
  protected readonly itens = signal<T[] | null>(null);
  protected readonly erroDaLista = signal('');
  protected readonly sucesso = signal('');

  protected readonly formularioAberto = signal(false);
  /** Item em edição; nulo com o formulário aberto significa cadastro novo. */
  protected readonly editando = signal<T | null>(null);

  protected readonly confirmando = signal<{ id: number; acao: AcaoDaLista } | null>(null);
  protected readonly envioDaAcao = new Envio();

  /** Uma coisa por vez: com formulário ou confirmação aberta, as outras ações esperam. */
  protected readonly ocupado = computed(
    () => this.formularioAberto() || this.confirmando() !== null,
  );

  private consulta?: Subscription;

  protected abstract listar(): Observable<T[]>;

  ngOnInit(): void {
    this.carregar();
  }

  /** Uma consulta nova cancela a anterior: a resposta atrasada não troca a lista. */
  protected carregar(): void {
    this.consulta?.unsubscribe();
    this.erroDaLista.set('');
    this.consulta = this.listar().subscribe({
      next: (itens) => this.itens.set(itens),
      error: (erro: unknown) => this.erroDaLista.set(lerMensagem(erro)),
    });
  }

  protected abrirFormulario(item: T | null): void {
    this.sucesso.set('');
    this.editando.set(item);
    this.formularioAberto.set(true);
  }

  protected fecharFormulario(): void {
    this.formularioAberto.set(false);
  }

  protected pedirConfirmacao(id: number, acao: AcaoDaLista): void {
    this.sucesso.set('');
    this.envioDaAcao.limpar();
    this.confirmando.set({ id, acao });
  }

  protected concluir(mensagem: string): void {
    this.formularioAberto.set(false);
    this.confirmando.set(null);
    this.sucesso.set(mensagem);
    this.carregar();
  }
}
