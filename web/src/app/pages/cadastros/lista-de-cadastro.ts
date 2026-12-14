import { Directive, computed } from '@angular/core';
import { Observable } from 'rxjs';
import { Envio } from '../../core/envio';
import { AcaoDaLista, ListaEditavel } from '../../shared/lista-editavel';

/** O que as abas de categorias, cofrinhos e cartões têm em comum: a lista e o próprio formulário (D-55). */
@Directive()
export abstract class ListaDeCadastro<T extends { id: number }> extends ListaEditavel<T> {
  protected abstract readonly envio: Envio;
  /** Cadastro, desativação, reativação ou exclusão enviada e ainda sem resposta (D-66). */
  readonly gravando = computed(() => this.envioDaAcao.enviando() || this.envio.enviando());

  protected abstract preencher(item: T | null): void;

  protected override abrirFormulario(item: T | null): void {
    this.envio.limpar();
    this.preencher(item);
    super.abrirFormulario(item);
  }

  /**
   * Sem pergunta, porque dá para desfazer (D-68). O item fica como o da vez até a resposta: as outras
   * ações esperam, e a recusa aparece na linha dele.
   */
  protected enviarReativacao(id: number, chamada: Observable<void>, mensagem: string): void {
    this.pedirConfirmacao(id, 'reativar');
    this.envioDaAcao.enviar(chamada, () => this.concluir(mensagem));
  }

  /** Ação com a linha aberta abaixo do item; a reativação só abre a dela se for recusada. */
  protected linhaAberta(id: number): AcaoDaLista | null {
    const pedido = this.confirmando();
    if (pedido?.id !== id || (pedido.acao === 'reativar' && !this.envioDaAcao.mensagem())) {
      return null;
    }
    return pedido.acao;
  }
}
