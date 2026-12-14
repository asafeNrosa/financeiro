import { Component, inject } from '@angular/core';
import { forkJoin, map } from 'rxjs';
import { CadastrosApi, nomeDaPessoa } from '../../../core/cadastros-api';
import { escreverData } from '../../../core/datas';
import { descreverForma } from '../../../core/formas';
import { Escopo, LancamentosApi, Saida } from '../../../core/lancamentos-api';
import { escreverReais } from '../../../core/numeros';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { LancarSaida } from '../../lancar/saida/lancar-saida';
import { ListaDoMes } from '../lista-do-mes';
import { Coluna, TabelaDeLancamentos } from '../tabela-de-lancamentos';

/** Saída com os nomes do cadastro, que a API devolve só como id. */
interface SaidaDoMes extends Saida {
  nomeDaCategoria: string;
  nomeDaForma: string;
}

/** RF-12 e B-06: saídas do mês, com editar e excluir (D-35, D-58). */
@Component({
  selector: 'app-saidas',
  imports: [AvisosDaLista, LancarSaida, TabelaDeLancamentos],
  templateUrl: './saidas.html',
})
export class Saidas extends ListaDoMes<SaidaDoMes> {
  private readonly lancamentos = inject(LancamentosApi);
  private readonly cadastros = inject(CadastrosApi);

  protected readonly colunas: Coluna<SaidaDoMes>[] = [
    { titulo: 'Data', valor: (saida) => escreverData(saida.data) },
    {
      titulo: 'Descrição',
      valor: (saida) => saida.descricao,
      etiqueta: ({ serieId, numeroParcela }) =>
        !serieId ? '' : numeroParcela ? `Parcela ${numeroParcela}` : 'Recorrente',
    },
    { titulo: 'Categoria', valor: (saida) => saida.nomeDaCategoria },
    { titulo: 'Forma', valor: (saida) => saida.nomeDaForma },
    {
      titulo: 'Responsável',
      valor: ({ responsavel }) => (responsavel ? nomeDaPessoa(responsavel) : ''),
    },
    { titulo: 'Valor', valor: (saida) => escreverReais(saida.valor), numero: true },
  ];

  protected readonly descrever = (saida: SaidaDoMes) =>
    `"${saida.descricao}" de ${escreverData(saida.data)}`;

  protected listar() {
    return forkJoin({
      saidas: this.lancamentos.listarSaidas(this.periodo()),
      categorias: this.cadastros.listarCategorias(),
      cartoes: this.cadastros.listarCartoes(),
      cofrinhos: this.cadastros.listarCofrinhos(),
    }).pipe(
      map(({ saidas, categorias, cartoes, cofrinhos }) =>
        saidas.map((saida) => ({
          ...saida,
          nomeDaCategoria: categorias.find(({ id }) => id === saida.categoriaId)?.nome ?? '',
          nomeDaForma: descreverForma(saida, cartoes, cofrinhos),
        })),
      ),
    );
  }

  protected excluir({ item, escopo }: { item: SaidaDoMes; escopo?: Escopo }): void {
    this.excluirItem(
      this.lancamentos.excluirSaida(item.id, escopo),
      escopo === 'esta-e-proximas'
        ? `Saída ${this.descrever(item)} e as próximas da série excluídas.`
        : `Saída ${this.descrever(item)} excluída.`,
    );
  }
}
