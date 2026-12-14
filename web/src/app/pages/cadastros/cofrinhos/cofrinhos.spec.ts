import { hoje, lerData } from '../../../core/datas';
import { abrirPagina, abrirTela, erro400, erro404, erro422 } from '../../../testing';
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

  describe('saldo atual e percentual da meta', () => {
    const urlDoSaldo = (id: number) => `${URL}/${id}/saldo?data=${lerData(hoje())}`;
    const saldoDe = (cofrinhoId: number, saldo: number, percentualMeta: number) => ({
      cofrinhoId,
      data: lerData(hoje()),
      saldo,
      percentualMeta,
    });
    const carro = { ...viagem, id: 10, nome: 'Carro', meta: 0, ativo: false };
    const barra = () => document.querySelector('progress');

    it('T50A_H05_MostraOSaldoEOPercentualQueAApiDevolve_SemCalcular', () => {
      const tela = abrir();
      // Não corresponde a saldo ÷ meta de propósito: a tela só mostra o que recebe (D-04).
      tela.responder('GET', urlDoSaldo(9), saldoDe(9, 1500.5, 0.4321));

      expect(tela.linha('Viagem')).toContain('R$ 5.000,00 R$ 1.500,50 43,21% da meta');
      expect(barra()?.position).toBeCloseTo(0.4321);
    });

    it('T50A_RN06_PedeOSaldoNaDataDeHojeEmSaoPaulo', () => {
      vi.useFakeTimers({ now: new Date('2027-03-06T01:30:00Z'), toFake: ['Date'] });
      try {
        const tela = abrir();
        tela.responder('GET', `${URL}/9/saldo?data=2027-03-05`, saldoDe(9, 1, 0.1));
        expect(tela.linha('Viagem')).toContain('R$ 1,00');
      } finally {
        vi.useRealTimers();
      }
    });

    it('T50A_RN07_CofrinhoSemMeta_MostraSemMetaNoLugarDoPercentual', () => {
      const tela = abrir([{ ...viagem, meta: 0 }]);
      tela.responder('GET', urlDoSaldo(9), saldoDe(9, 300, 0));

      expect(tela.linha('Viagem')).toContain('R$ 300,00 Sem meta');
      expect(tela.linha('Viagem')).not.toContain('%');
      expect(barra()).toBeNull();
    });

    it('T50A_AcimaDe100PorCento_MostraOValorInteiroEABarraCheia', () => {
      const tela = abrir();
      tela.responder('GET', urlDoSaldo(9), saldoDe(9, 62500, 12.5));

      expect(tela.linha('Viagem')).toContain('R$ 62.500,00 1.250,00% da meta');
      expect(barra()?.position).toBe(1);
    });

    it('T50A_SaldoNegativo_FicaEmVermelhoComOSinalEABarraVazia', () => {
      const tela = abrir();
      tela.responder('GET', urlDoSaldo(9), saldoDe(9, -250, -0.05));

      expect(tela.linha('Viagem')).toContain('-R$ 250,00 -5,00% da meta');
      expect(document.querySelector('td .erro')?.textContent).toContain('250,00');
      expect(barra()?.position).toBe(0);
    });

    it('T50A_CadaItemCarregaPorSi_InclusiveODesativado_SemTravarALista', () => {
      const tela = abrir([viagem, carro]);
      expect(tela.linha('Viagem')).toContain('Carregando…');
      expect(tela.linha('Carro')).toContain('Carregando…');
      expect(tela.botao('Editar Viagem')?.disabled).toBe(false);

      tela.responder('GET', urlDoSaldo(10), saldoDe(10, 80, 0));
      expect(tela.linha('Carro')).toContain('Desativado');
      expect(tela.linha('Carro')).toContain('R$ 80,00 Sem meta');
      expect(tela.linha('Viagem')).toContain('Carregando…');
    });

    it('T50A_FalhaEmUm_MostraOTextoDaApiNele_ETentaDeNovoSoEle', () => {
      const tela = abrir([viagem, carro]);
      tela.responder('GET', urlDoSaldo(9), erro404('Cofrinho não encontrado.'), 404);
      tela.responder('GET', urlDoSaldo(10), saldoDe(10, 80, 0));
      expect(tela.linha('Viagem')).toContain('Cofrinho não encontrado.');
      expect(tela.linha('Carro')).toContain('R$ 80,00 Sem meta');

      tela.clicar('Tentar de novo o saldo de Viagem');
      expect(tela.linha('Viagem')).toContain('Carregando…');
      tela.responder('GET', urlDoSaldo(9), saldoDe(9, 500, 0.1));
      expect(tela.linha('Viagem')).toContain('R$ 500,00 10,00% da meta');
      tela.http.verify();
    });

    it('T50A_SemRespostaDaApi_MostraOTextoProprioEmPortugues', () => {
      const tela = abrir();
      tela.responder('GET', urlDoSaldo(9), null, 504);

      expect(tela.linha('Viagem')).toContain('O servidor não respondeu como esperado.');
    });

    it('T50A_DepoisDeSalvar_ConsultaDeNovoEDescartaARespostaAtrasada', () => {
      const tela = abrir();
      const atrasada = tela.http.expectOne(urlDoSaldo(9));
      tela.clicar('Editar Viagem');
      tela.digitar('Meta (R$)', '1.000,00');
      tela.clicar('Salvar');
      tela.responder('PUT', `${URL}/9`, { ...viagem, meta: 1000 });
      tela.responder('GET', URL, [{ ...viagem, meta: 1000 }]);

      expect(atrasada.cancelled).toBe(true);
      tela.responder('GET', urlDoSaldo(9), saldoDe(9, 500, 0.5));
      expect(tela.linha('Viagem')).toContain('R$ 1.000,00 R$ 500,00 50,00% da meta');
    });

    it('T50A_SaldoCarregando_NaoBloqueiaASaidaDaTela', async () => {
      const tela = await abrirPagina('/cadastros/cofrinhos');
      tela.responder('GET', URL, [viagem]);
      const pendente = tela.http.expectOne(urlDoSaldo(9));
      await tela.seguir('Cartões');

      expect(tela.endereco()).toBe('/cadastros/cartoes');
      expect(pendente.cancelled).toBe(true);
    });
  });
});
