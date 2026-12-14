import { Component, inject } from '@angular/core';
import { forkJoin, map } from 'rxjs';
import { CadastrosApi, nomeDaPessoa } from '../../../core/cadastros-api';
import { escreverData } from '../../../core/datas';
import { Deposito, LancamentosApi } from '../../../core/lancamentos-api';
import { escreverReais } from '../../../core/numeros';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { LancarDeposito } from '../../lancar/deposito/lancar-deposito';
import { ListaDoMes } from '../lista-do-mes';
import { Coluna, TabelaDeLancamentos } from '../tabela-de-lancamentos';

interface DepositoDoMes extends Deposito {
  nomeDoCofrinho: string;
}

/** RF-12: depósitos em cofrinho do mês, com editar e excluir (D-39, D-58). */
@Component({
  selector: 'app-depositos',
  imports: [AvisosDaLista, LancarDeposito, TabelaDeLancamentos],
  templateUrl: './depositos.html',
})
export class Depositos extends ListaDoMes<DepositoDoMes> {
  private readonly lancamentos = inject(LancamentosApi);
  private readonly cadastros = inject(CadastrosApi);

  protected readonly colunas: Coluna<DepositoDoMes>[] = [
    { titulo: 'Data', valor: (deposito) => escreverData(deposito.data) },
    { titulo: 'Cofrinho', valor: (deposito) => deposito.nomeDoCofrinho },
    { titulo: 'Saiu da conta de', valor: (deposito) => nomeDaPessoa(deposito.contaOrigem) },
    { titulo: 'Valor', valor: (deposito) => escreverReais(deposito.valor), numero: true },
  ];

  protected readonly descrever = (deposito: DepositoDoMes) =>
    `depósito em "${deposito.nomeDoCofrinho}" de ${escreverData(deposito.data)}`;

  protected listar() {
    return forkJoin({
      depositos: this.lancamentos.listarDepositos(this.periodo()),
      cofrinhos: this.cadastros.listarCofrinhos(),
    }).pipe(
      map(({ depositos, cofrinhos }) =>
        depositos.map((deposito) => ({
          ...deposito,
          nomeDoCofrinho: cofrinhos.find(({ id }) => id === deposito.cofrinhoId)?.nome ?? '',
        })),
      ),
    );
  }

  protected excluir({ item }: { item: DepositoDoMes }): void {
    this.excluirItem(
      this.lancamentos.excluirDeposito(item.id),
      `Excluído: ${this.descrever(item)}.`,
    );
  }
}
