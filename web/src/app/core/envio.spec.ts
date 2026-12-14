import { HttpErrorResponse } from '@angular/common/http';
import { Observable, throwError } from 'rxjs';
import { erro400, erro404 } from '../testing';
import { Envio, SEM_RESPOSTA } from './envio';

describe('Envio', () => {
  const falhar = (envio: Envio, status: number, error: unknown) =>
    envio.enviar(
      throwError(() => new HttpErrorResponse({ status, error })),
      () => expect.unreachable(),
    );

  it('T41_Erro400_VaiParaOCampoDaTela', () => {
    const envio = new Envio(['nome']);
    falhar(envio, 400, erro400('nome', 'O nome é obrigatório.'));

    expect(envio.erros()).toEqual({ nome: 'O nome é obrigatório.' });
    expect(envio.mensagem()).toBe('');
  });

  it('T41_Erro400_DeCampoQueATelaNaoTem_ApareceNoAviso', () => {
    const envio = new Envio(['nome']);
    falhar(envio, 400, erro400('outro', 'Campo ruim.'));

    expect(envio.mensagem()).toBe('Campo ruim.');
  });

  it('T41_Erro404_MostraAMensagemDaApi', () => {
    const envio = new Envio();
    falhar(envio, 404, erro404('Cartão não encontrado.'));

    expect(envio.mensagem()).toBe('Cartão não encontrado.');
  });

  it('T41_ApiForaDoAr_MostraTextoProprioEPermiteTentarDeNovo', () => {
    const envio = new Envio();
    falhar(envio, 500, 'proxy error');

    expect(envio.mensagem()).toBe(SEM_RESPOSTA);
    expect(envio.enviando()).toBe(false);
  });

  it('T41_CliqueDuplo_EnviaUmaVezSo', () => {
    const envio = new Envio();
    let assinaturas = 0;
    const chamada = new Observable<void>(() => {
      assinaturas++;
    });
    envio.enviar(chamada, () => undefined);
    envio.enviar(chamada, () => undefined);

    expect(assinaturas).toBe(1);
  });
});
