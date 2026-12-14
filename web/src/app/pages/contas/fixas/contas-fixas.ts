import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { forkJoin, map } from 'rxjs';
import { CadastrosApi } from '../../../core/cadastros-api';
import { ROTULO_DO_ALERTA } from '../../../core/contas-api';
import { escreverData } from '../../../core/datas';
import { Envio } from '../../../core/envio';
import { descreverForma } from '../../../core/formas';
import { FORMA, LancamentosApi, SITUACAO, Saida } from '../../../core/lancamentos-api';
import { escreverReais } from '../../../core/numeros';
import { periodoDaData } from '../../../core/periodo';
import { AvisosDaLista } from '../../../shared/avisos-da-lista';
import { ListaDoMes } from '../../lancamentos/lista-do-mes';
import { AlertasAtuais } from '../alertas-atuais';
import { Pagamento } from '../pagamento';

/** Saída com vencimento e o que a tela mostra dela. */
interface Conta extends Saida {
  nomeDaForma: string;
  vence: string;
  /** Mês e cartão da fatura que cobra a conta no crédito (D-36). */
  fatura: { cartao: number; ano: number; mes: number } | null;
}

/** RF-08: contas com vencimento no mês e a marcação de paga (D-36, D-59). */
@Component({
  selector: 'app-contas-fixas',
  imports: [AvisosDaLista, Pagamento, RouterLink],
  templateUrl: './contas-fixas.html',
})
export class ContasFixas extends ListaDoMes<Conta> {
  private readonly lancamentos = inject(LancamentosApi);
  private readonly cadastros = inject(CadastrosApi);
  protected readonly alertas = inject(AlertasAtuais);
  protected override readonly envioDaAcao = new Envio(['dataPagamento']);

  protected readonly FORMA = FORMA;
  protected readonly SITUACAO = SITUACAO;
  protected readonly ROTULO_DO_ALERTA = ROTULO_DO_ALERTA;
  protected readonly escreverData = escreverData;
  protected readonly escreverReais = escreverReais;

  protected readonly descrever = (conta: Conta) =>
    `"${conta.descricao}" de ${escreverData(conta.vence)}`;

  protected listar() {
    return forkJoin({
      saidas: this.lancamentos.listarSaidas(this.periodo()),
      cartoes: this.cadastros.listarCartoes(),
      cofrinhos: this.cadastros.listarCofrinhos(),
    }).pipe(
      map(({ saidas, cartoes, cofrinhos }) =>
        saidas.flatMap((saida): Conta[] => {
          if (!saida.vencimento) {
            return [];
          }
          const { cartaoId, faturaReferencia } = saida;
          return [
            {
              ...saida,
              nomeDaForma: descreverForma(saida, cartoes, cofrinhos),
              // No crédito, o vencimento da saída é o dia da compra (D-57).
              vence: saida.faturaVencimento ?? saida.vencimento,
              fatura:
                cartaoId && faturaReferencia
                  ? { cartao: cartaoId, ...periodoDaData(faturaReferencia) }
                  : null,
            },
          ];
        }),
      ),
    );
  }

  protected pagar(conta: Conta, dataPagamento: string | null): void {
    this.envioDaAcao.enviar(this.lancamentos.pagarSaida(conta.id, dataPagamento), (paga) => {
      const data = paga.dataPagamento ? ` em ${escreverData(paga.dataPagamento)}` : '';
      this.concluir(`Conta ${this.descrever(conta)} marcada como paga${data}.`);
      this.alertas.carregar();
    });
  }
}
