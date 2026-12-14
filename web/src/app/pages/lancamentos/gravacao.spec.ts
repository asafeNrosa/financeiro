import { abrirPagina, erro422 } from '../../testing';

const LISTA = '/api/entradas?ano=2027&mes=3';
const ENDERECO = '/lancamentos/entradas?ano=2027&mes=3';
const AGUARDE = 'Aguarde: a gravação ainda não terminou.';
const salario = {
  id: 5,
  data: '2027-03-01',
  tipo: 1,
  valor: 3000,
  pessoa: 1,
  descricao: 'Salário',
};

/** Pendência da T-42a: sair durante a gravação tirava da tela a resposta da API (D-64). */
describe('Sair de Lançamentos durante uma gravação', () => {
  afterEach(() => document.body.replaceChildren());

  async function abrir() {
    const tela = await abrirPagina(ENDERECO);
    tela.responder('GET', LISTA, [salario]);
    const acao = (nome: string) =>
      [...document.querySelectorAll('button')].find((botao) =>
        botao.getAttribute('aria-label')?.startsWith(nome),
      )!;
    const trocarMes = async (mes: string) => {
      const campo = document.querySelector<HTMLSelectElement>('[aria-label="Mês"]')!;
      campo.value = mes;
      campo.dispatchEvent(new Event('change'));
      await tela.esperar();
      return campo.value;
    };
    return {
      ...tela,
      trocarMes,
      salvar: async () => {
        acao('Editar').click();
        await tela.esperar();
        tela.digitar('Valor (R$)', '3500');
        tela.clicar('Salvar');
      },
      excluir: async () => {
        acao('Excluir').click();
        await tela.esperar();
        tela.clicar('Excluir');
      },
    };
  }

  it('T48_T42A_TrocarDeMesSalvando_Espera_EAConfirmacaoAparece', async () => {
    const tela = await abrir();
    await tela.salvar();
    expect(tela.texto()).not.toContain(AGUARDE);

    await tela.seguir('Próximo mês ›');
    expect(await tela.trocarMes('8')).toBe('3'); // o seletor volta ao mês da tela
    expect(tela.endereco()).toBe(ENDERECO);
    expect(tela.texto()).toContain(AGUARDE);

    tela.responder('PUT', '/api/entradas/5', { ...salario, valor: 3500 });
    tela.responder('GET', LISTA, [{ ...salario, valor: 3500 }]);
    expect(tela.texto()).toContain('Entrada salva');
    expect(tela.texto()).not.toContain(AGUARDE);

    await tela.seguir('Próximo mês ›');
    expect(tela.endereco()).toBe('/lancamentos/entradas?ano=2027&mes=4');
  });

  it('T48_T42A_TrocarDeAbaOuDeTelaSalvando_Espera_EARecusaAparece', async () => {
    const tela = await abrir();
    await tela.salvar();
    await tela.seguir('Depósitos');
    await tela.irPara('/painel');
    expect(tela.endereco()).toBe(ENDERECO);

    const mensagem = 'Lançamento recusado: o saldo da conta de Ari ficaria negativo.';
    tela.responder('PUT', '/api/entradas/5', erro422(mensagem), 422);
    expect(tela.aviso()).toBe(mensagem);
    expect(tela.valor('Valor (R$)')).toBe('3500');

    await tela.seguir('Depósitos');
    expect(tela.endereco()).toBe('/lancamentos/depositos?ano=2027&mes=3');
  });

  it('T48_T42A_TrocarDeAbaExcluindo_Espera_EAConfirmacaoAparece', async () => {
    const tela = await abrir();
    await tela.excluir();
    await tela.seguir('Saídas');
    expect(tela.endereco()).toBe(ENDERECO);
    expect(tela.texto()).toContain(AGUARDE);

    tela.responder('DELETE', '/api/entradas/5', null, 204);
    tela.responder('GET', LISTA, []);
    expect(document.querySelector('app-avisos-da-lista .sucesso')!.textContent).not.toBe('');
  });

  it('T48_D58_SemGravacao_TrocarDeMesContinuaLivre', async () => {
    const tela = await abrir();
    [...document.querySelectorAll('button')]
      .find((botao) => botao.getAttribute('aria-label')?.startsWith('Editar'))!
      .click();
    await tela.esperar();

    expect(await tela.trocarMes('8')).toBe('8');
    expect(tela.endereco()).toBe('/lancamentos/entradas?ano=2027&mes=8');
    expect(tela.botao('Salvar')).toBeUndefined();
  });
});
