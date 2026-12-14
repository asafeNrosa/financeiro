import { Component, inject } from '@angular/core';
import { nomeDaPessoa } from '../../../core/cadastros-api';
import { escreverData } from '../../../core/datas';
import { Entrada, LancamentosApi, nomeDoTipo } from '../../../core/lancamentos-api';
import { escreverReais } from '../../../core/numeros';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { LancarEntrada } from '../../lancar/entrada/lancar-entrada';
import { ListaDoMes } from '../lista-do-mes';
import { Coluna, TabelaDeLancamentos } from '../tabela-de-lancamentos';

/** RF-12 e RN-14: entradas do mês, com editar e excluir (D-30, D-58). */
@Component({
  selector: 'app-entradas',
  imports: [AvisosDaLista, LancarEntrada, TabelaDeLancamentos],
  templateUrl: './entradas.html',
})
export class Entradas extends ListaDoMes<Entrada> {
  private readonly lancamentos = inject(LancamentosApi);

  protected readonly colunas: Coluna<Entrada>[] = [
    { titulo: 'Data', valor: (entrada) => escreverData(entrada.data) },
    { titulo: 'Tipo', valor: (entrada) => nomeDoTipo(entrada.tipo) },
    { titulo: 'Descrição', valor: (entrada) => entrada.descricao ?? '' },
    { titulo: 'Conta de', valor: (entrada) => nomeDaPessoa(entrada.pessoa) },
    { titulo: 'Valor', valor: (entrada) => escreverReais(entrada.valor), numero: true },
  ];

  protected readonly descrever = (entrada: Entrada) =>
    `"${entrada.descricao ?? nomeDoTipo(entrada.tipo)}" de ${escreverData(entrada.data)}`;

  protected listar() {
    return this.lancamentos.listarEntradas(this.periodo());
  }

  protected excluir({ item }: { item: Entrada }): void {
    this.excluirItem(
      this.lancamentos.excluirEntrada(item.id),
      `Entrada ${this.descrever(item)} excluída.`,
    );
  }
}
