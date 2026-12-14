import { Component, ElementRef, effect, inject, signal, viewChild } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Envio, ErrosPorCampo } from '../../core/envio';
import { ImportacaoApi, RelatorioDaImportacao } from '../../core/importacao-api';
import { INTEIRO_INVALIDO, lerInteiro } from '../../core/numeros';
import { Campo } from '../../shared/campo';
import { AvisoDeEspera, TelaQueGrava } from '../../shared/espera-da-gravacao';
import { Relatorio } from './relatorio/relatorio';

/** O mesmo limite da API (D-49), para não enviar à toa um arquivo que ela recusaria. */
const TAMANHO_MAXIMO = 5 * 1024 * 1024;

function conferirArquivo(arquivo: File | null): string {
  if (arquivo && !arquivo.name.toLowerCase().endsWith('.xlsx')) {
    return 'Escolha um arquivo .xlsx.';
  }
  return arquivo && arquivo.size > TAMANHO_MAXIMO ? 'O arquivo deve ter no máximo 5 MB.' : '';
}

/** RF-21: envia a planilha e mostra o relatório da API (D-63). */
@Component({
  selector: 'app-importar',
  imports: [AvisoDeEspera, Campo, ReactiveFormsModule, Relatorio],
  templateUrl: './importar.html',
})
export class Importar extends TelaQueGrava {
  private readonly api = inject(ImportacaoApi);
  private readonly campoDoArquivo =
    viewChild.required<ElementRef<HTMLInputElement>>('campoDoArquivo');

  protected readonly form = new FormGroup({ ano: new FormControl('', { nonNullable: true }) });
  protected readonly envio = new Envio(['ano', 'arquivo']);
  override readonly gravando = this.envio.enviando;
  protected readonly importada = signal<{
    arquivo: string;
    relatorio: RelatorioDaImportacao;
  } | null>(null);

  constructor() {
    super();
    // Importado ou recusado, o arquivo precisa ser escolhido de novo: o navegador não envia o que mudou no disco.
    effect(() => {
      if (this.importada() || this.envio.erros()['arquivo']) {
        this.campoDoArquivo().nativeElement.value = '';
      }
    });
  }

  protected importar(): void {
    if (this.envio.enviando()) {
      return;
    }
    const arquivo = this.campoDoArquivo().nativeElement.files?.[0] ?? null;
    const ano = lerInteiro(this.form.getRawValue().ano);
    const erroDoArquivo = conferirArquivo(arquivo);
    if (erroDoArquivo || ano === undefined) {
      const erros: ErrosPorCampo = {
        ...(erroDoArquivo && { arquivo: erroDoArquivo }),
        ...(ano === undefined && { ano: INTEIRO_INVALIDO }),
      };
      this.envio.limpar();
      this.envio.erros.set(erros);
      return;
    }

    this.importada.set(null);
    this.envio.enviar(this.api.importar(ano, arquivo), (relatorio) =>
      this.importada.set({ arquivo: arquivo?.name ?? '', relatorio }),
    );
  }
}
