import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { Observable } from 'rxjs';

export type ErrosPorCampo = Record<string, string>;

export const SEM_RESPOSTA = 'O servidor não respondeu como esperado. Tente de novo em instantes.';

interface ProblemDetails {
  title: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

function lerProblema(erro: unknown): ProblemDetails | null {
  const corpo = erro instanceof HttpErrorResponse ? erro.error : null;
  return corpo && typeof corpo === 'object' && typeof corpo.title === 'string' ? corpo : null;
}

/** Mensagem da API para avisos que não são de um campo; no 400, o texto de cada erro (D-19). */
export function lerMensagem(erro: unknown): string {
  const problema = lerProblema(erro);
  const erros = Object.values(problema?.errors ?? {}).flat();
  return erros.length > 0 ? erros.join(' ') : (problema?.detail ?? SEM_RESPOSTA);
}

/**
 * Estado de uma chamada que grava: enviando, erros por campo (400) e aviso geral
 * (422, 404, API fora do ar ou 400 de um campo que a tela não tem), conforme o D-55.
 */
export class Envio {
  readonly enviando = signal(false);
  readonly erros = signal<ErrosPorCampo>({});
  readonly mensagem = signal('');

  constructor(private readonly campos: readonly string[] = []) {}

  limpar(): void {
    this.erros.set({});
    this.mensagem.set('');
  }

  enviar<T>(chamada: Observable<T>, aoConcluir: (resposta: T) => void): void {
    if (this.enviando()) {
      return;
    }
    this.limpar();
    this.enviando.set(true);
    chamada.subscribe({
      next: (resposta) => {
        this.enviando.set(false);
        aoConcluir(resposta);
      },
      error: (erro: unknown) => {
        this.enviando.set(false);
        this.mostrar(erro);
      },
    });
  }

  private mostrar(erro: unknown): void {
    const recebidos = Object.entries(lerProblema(erro)?.errors ?? {});
    const naTela = recebidos.filter(([campo]) => this.campos.includes(campo));
    const foraDaTela = recebidos.filter(([campo]) => !this.campos.includes(campo));

    this.erros.set(Object.fromEntries(naTela.map(([campo, textos]) => [campo, textos.join(' ')])));
    if (foraDaTela.length > 0) {
      this.mensagem.set(foraDaTela.flatMap(([, textos]) => textos).join(' '));
    } else if (naTela.length === 0) {
      this.mensagem.set(lerMensagem(erro));
    }
  }
}
