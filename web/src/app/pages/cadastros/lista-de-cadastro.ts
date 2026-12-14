import { Directive, computed } from '@angular/core';
import { Envio } from '../../core/envio';
import { ListaEditavel } from '../../shared/lista-editavel';

/** O que as abas de categorias, cofrinhos e cartões têm em comum: a lista e o próprio formulário (D-55). */
@Directive()
export abstract class ListaDeCadastro<T extends { id: number }> extends ListaEditavel<T> {
  protected abstract readonly envio: Envio;
  /** Cadastro, desativação ou exclusão enviada e ainda sem resposta (D-66). */
  readonly gravando = computed(() => this.envioDaAcao.enviando() || this.envio.enviando());

  protected abstract preencher(item: T | null): void;

  protected override abrirFormulario(item: T | null): void {
    this.envio.limpar();
    this.preencher(item);
    super.abrirFormulario(item);
  }
}
