import { Component, inject } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { CadastrosApi, Categoria } from '../../../core/cadastros-api';
import { Envio } from '../../../core/envio';
import { Campo } from '../../../shared/campo';
import { Confirmacao } from '../../../shared/confirmacao';
import { FocoInicial } from '../../../shared/foco-inicial';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { ListaDeCadastro } from '../lista-de-cadastro';

/** RF-01 e B-05: criar, renomear, desativar e reativar categorias; excluir não existe. */
@Component({
  selector: 'app-categorias',
  imports: [ReactiveFormsModule, AvisosDaLista, Campo, Confirmacao, FocoInicial],
  templateUrl: './categorias.html',
})
export class Categorias extends ListaDeCadastro<Categoria> {
  private readonly api = inject(CadastrosApi);

  protected readonly envio = new Envio(['nome']);
  protected readonly form = new FormGroup({
    nome: new FormControl('', { nonNullable: true }),
  });

  protected listar() {
    return this.api.listarCategorias();
  }

  protected preencher(categoria: Categoria | null): void {
    this.form.setValue({ nome: categoria?.nome ?? '' });
  }

  protected salvar(): void {
    const { nome } = this.form.getRawValue();
    const editando = this.editando();
    const chamada = editando
      ? this.api.renomearCategoria(editando.id, nome)
      : this.api.criarCategoria(nome);
    this.envio.enviar(chamada, (salva) => this.concluir(`Categoria "${salva.nome}" salva.`));
  }

  protected desativar(categoria: Categoria): void {
    this.envioDaAcao.enviar(this.api.desativarCategoria(categoria.id), () =>
      this.concluir(`Categoria "${categoria.nome}" desativada.`),
    );
  }

  protected reativar(categoria: Categoria): void {
    this.enviarReativacao(
      categoria.id,
      this.api.reativarCategoria(categoria.id),
      `Categoria "${categoria.nome}" reativada.`,
    );
  }
}
