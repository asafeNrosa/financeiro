import { abrirTela, erro400, erro422 } from '../../../testing';
import { Cofrinhos } from './cofrinhos';

const URL = '/api/cofrinhos';
const viagem = {
  id: 9,
  nome: 'Viagem',
  titular: 3,
  objetivo: 'Praia',
  saldoInicial: 1234.5,
  meta: 5000,
  ativo: true,
};

describe('Cofrinhos', () => {
  function abrir(cofrinhos: object[] = [viagem]) {
    const tela = abrirTela(Cofrinhos);
    tela.responder('GET', URL, cofrinhos);
    return tela;
  }

  it('T41_Lista_MostraTitularEDinheiroEmReais', () => {
    expect(abrir().linha('Viagem')).toContain('Compartilhado R$ 1.234,50 R$ 5.000,00');
  });

  it('T41_CriarCofrinho_ComTitularCompartilhado_EnviaSaldoInicialEMeta', () => {
    const tela = abrir([]);
    tela.clicar('Novo cofrinho');
    expect(tela.opcoes('Titular')).toEqual(['Escolha…', 'Ari', 'Asafe', 'Compartilhado']);
    tela.digitar('Nome', 'Viagem');
    tela.escolher('Titular', 'Compartilhado');
    tela.digitar('Objetivo (opcional)', 'Praia');
    tela.digitar('Saldo inicial (R$)', '1.234,50');
    tela.digitar('Meta (R$)', '5000');
    tela.clicar('Salvar');

    expect(tela.responder('POST', URL, viagem, 201)).toEqual({
      nome: 'Viagem',
      titular: 3,
      objetivo: 'Praia',
      saldoInicial: 1234.5,
      meta: 5000,
    });
    tela.responder('GET', URL, [viagem]);
  });

  it('T41_EditarCofrinho_NaoDeixaMudarOSaldoInicial', () => {
    const tela = abrir();
    tela.clicar('Editar Viagem');
    expect(tela.existeCampo('Saldo inicial (R$)')).toBe(false);
    expect(tela.texto()).toContain('Saldo inicial: R$ 1.234,50.');

    tela.digitar('Meta (R$)', '6.000,00');
    tela.clicar('Salvar');

    expect(tela.responder('PUT', `${URL}/9`, { ...viagem, meta: 6000 })).toEqual({
      nome: 'Viagem',
      titular: 3,
      objetivo: 'Praia',
      meta: 6000,
    });
    tela.responder('GET', URL, [{ ...viagem, meta: 6000 }]);
    expect(tela.linha('Viagem')).toContain('R$ 6.000,00');
  });

  it('T41_CamposEmBranco_MostraO400DaApiNoCampo', () => {
    const tela = abrir([]);
    tela.clicar('Novo cofrinho');
    tela.clicar('Salvar');

    const recusa = erro400('titular', 'Informe o titular.');
    expect(tela.responder('POST', URL, recusa, 400)).toMatchObject({ titular: null, meta: null });
    expect(tela.erro('Titular')).toBe('Informe o titular.');
  });

  it('T41_CA11_ExclusaoRecusada_MostraO422EOfereceDesativar', () => {
    const tela = abrir();
    tela.clicar('Excluir Viagem');
    tela.clicar('Excluir');
    const mensagem = 'O cofrinho tem saldo e não pode ser excluído. Você pode desativá-lo.';
    tela.responder('DELETE', `${URL}/9`, erro422(mensagem), 422);
    expect(tela.aviso()).toBe(mensagem);

    tela.clicar('Desativar em vez de excluir');
    tela.clicar('Desativar');
    tela.responder('POST', `${URL}/9/desativar`, null, 204);
    tela.responder('GET', URL, [{ ...viagem, ativo: false }]);
    expect(tela.linha('Viagem')).toContain('Desativado');
  });

  it('T41_DesativacaoRecusada_MostraAMensagemDaApi', () => {
    const tela = abrir();
    tela.clicar('Desativar Viagem');
    tela.clicar('Desativar');
    tela.responder('POST', `${URL}/9/desativar`, erro422('Recusado pela API.'), 422);

    expect(tela.aviso()).toBe('Recusado pela API.');
  });

  it('T41_ExcluirCofrinho_SemUso_TiraDaLista', () => {
    const tela = abrir();
    tela.clicar('Excluir Viagem');
    tela.clicar('Excluir');
    tela.responder('DELETE', `${URL}/9`, null, 204);
    tela.responder('GET', URL, []);

    expect(tela.texto()).toContain('Cofrinho "Viagem" excluído.');
    expect(tela.linha('Viagem')).toBe('');
  });

  it('CA30_T49B_ReativarCofrinho_EnviaSemConfirmacao_EVoltaAtivoNaLista', () => {
    const tela = abrir([{ ...viagem, ativo: false }]);
    expect(tela.botao('Desativar Viagem')).toBeUndefined();

    tela.clicar('Reativar Viagem');
    expect(tela.linhas()).toHaveLength(1);
    expect(tela.botao('Excluir Viagem')?.disabled).toBe(true);
    expect(tela.responder('POST', `${URL}/9/reativar`, null, 204)).toBeNull();
    tela.responder('GET', URL, [viagem]);

    expect(tela.texto()).toContain('Cofrinho "Viagem" reativado.');
    expect(tela.linha('Viagem')).not.toContain('Desativado');
    expect(tela.linha('Viagem')).toContain('Compartilhado R$ 1.234,50 R$ 5.000,00');
    expect(tela.botao('Reativar Viagem')).toBeUndefined();
    expect(tela.botao('Desativar Viagem')?.disabled).toBe(false);
  });

  it('T49B_ReativacaoDeCofrinhoRecusada_MostraAMensagemNaLinha', () => {
    const tela = abrir([{ ...viagem, ativo: false }]);
    tela.clicar('Reativar Viagem');
    tela.responder('POST', `${URL}/9/reativar`, erro422('Recusado pela API.'), 422);

    expect(tela.aviso()).toBe('Recusado pela API.');
    expect(tela.linha('Viagem')).toContain('Desativado');
    tela.clicar('Fechar');
    expect(tela.botao('Reativar Viagem')?.disabled).toBe(false);
  });

  it('T49B_DesativarCofrinho_AvisaQuePodeSerReativado', () => {
    const tela = abrir();
    tela.clicar('Desativar Viagem');

    expect(tela.texto()).toContain('ele não aceitará novos. Você pode reativá-lo depois.');
    expect(tela.texto()).not.toContain('não permite reativar');
  });
});
