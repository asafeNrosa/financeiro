import { Component, inject } from '@angular/core';
import { nomeDaPessoa } from '../../../core/cadastros-api';
import { escreverData } from '../../../core/datas';
import { LancamentosApi, Transferencia } from '../../../core/lancamentos-api';
import { escreverReais } from '../../../core/numeros';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { LancarTransferencia } from '../../lancar/transferencia/lancar-transferencia';
import { ListaDoMes } from '../lista-do-mes';
import { Coluna, TabelaDeLancamentos } from '../tabela-de-lancamentos';

/** RF-12: transferências do mês, com editar e excluir (D-40, D-58). */
@Component({
  selector: 'app-transferencias',
  imports: [AvisosDaLista, LancarTransferencia, TabelaDeLancamentos],
  templateUrl: './transferencias.html',
})
export class Transferencias extends ListaDoMes<Transferencia> {
  private readonly lancamentos = inject(LancamentosApi);

  protected readonly colunas: Coluna<Transferencia>[] = [
    { titulo: 'Data', valor: (transferencia) => escreverData(transferencia.data) },
    { titulo: 'Descrição', valor: (transferencia) => transferencia.descricao },
    { titulo: 'De', valor: (transferencia) => nomeDaPessoa(transferencia.origem) },
    { titulo: 'Para', valor: (transferencia) => nomeDaPessoa(transferencia.destino) },
    {
      titulo: 'Valor',
      valor: (transferencia) => escreverReais(transferencia.valor),
      numero: true,
    },
  ];

  protected readonly descrever = (transferencia: Transferencia) =>
    `"${transferencia.descricao}" de ${escreverData(transferencia.data)}`;

  protected listar() {
    return this.lancamentos.listarTransferencias(this.periodo());
  }

  protected excluir({ item }: { item: Transferencia }): void {
    this.excluirItem(
      this.lancamentos.excluirTransferencia(item.id),
      `Transferência ${this.descrever(item)} excluída.`,
    );
  }
}
