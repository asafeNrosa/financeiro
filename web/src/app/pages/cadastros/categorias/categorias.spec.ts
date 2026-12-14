import { abrirTela, erro404, erro422 } from '../../../testing';
import { Categorias } from './categorias';

const URL = '/api/categorias';
const casa = { id: 1, nome: 'Casa', ativa: true };
const antiga = { id: 20, nome: 'Antiga', ativa: false };

describe('Categorias', () => {
  function abrir() {
    const tela = abrirTela(Categorias);
    tela.responder('GET', URL, [antiga, casa]);
    return tela;
  }

  it('T41_CriarCategoria_EnviaONomeERecarregaALista', () => {
    const tela = abrir();
    tela.clicar('Nova categoria');
    tela.digitar('Nome', 'Pets');
    tela.clicar('Salvar');

    const pets = { id: 21, nome: 'Pets', ativa: true };
    expect(tela.responder('POST', URL, pets, 201)).toEqual({ nome: 'Pets' });
    tela.responder('GET', URL, [casa, pets]);
    expect(tela.linha('Pets')).toContain('Renomear');
  });

  it('T41_RenomearCategoria_ComNomeRepetido_MostraO422EMantemODigitado', () => {
    const tela = abrir();
    tela.clicar('Renomear Casa');
    expect(tela.valor('Nome')).toBe('Casa');
    tela.digitar('Nome', 'Antiga');
    tela.clicar('Salvar');

    const recusa = erro422('Já existe uma categoria com esse nome.');
    expect(tela.responder('PUT', `${URL}/1`, recusa, 422)).toEqual({ nome: 'Antiga' });
    expect(tela.aviso()).toBe('Já existe uma categoria com esse nome.');
    expect(tela.valor('Nome')).toBe('Antiga');
  });

  it('T41_DesativarCategoria_PedeConfirmacaoEDepoisMostraAEtiqueta', () => {
    const tela = abrir();
    tela.clicar('Desativar Casa');
    tela.http.expectNone(`${URL}/1/desativar`);
    expect(tela.texto()).toContain('não aparecerá para lançamentos novos');

    tela.clicar('Desativar');
    tela.responder('POST', `${URL}/1/desativar`, null, 204);
    tela.responder('GET', URL, [antiga, { ...casa, ativa: false }]);
    expect(tela.linha('Casa')).toContain('Desativada');
  });

  it('T41_Categoria_NuncaOfereceExcluir_EDesativadaNaoOfereceDesativar', () => {
    const tela = abrir();

    expect(tela.texto()).not.toContain('Excluir');
    expect(tela.botao('Desativar Antiga')).toBeUndefined();
    expect(tela.botao('Renomear Antiga')).toBeDefined();
  });

  it('CA30_T49B_ReativarCategoria_EnviaSemConfirmacao_EVoltaAtivaNaLista', () => {
    const tela = abrir();
    expect(tela.botao('Reativar Casa')).toBeUndefined();

    tela.clicar('Reativar Antiga');
    expect(tela.responder('POST', `${URL}/20/reativar`, null, 204)).toBeNull();
    tela.responder('GET', URL, [{ ...antiga, ativa: true }, casa]);

    expect(tela.texto()).toContain('Categoria "Antiga" reativada.');
    expect(tela.linha('Antiga')).not.toContain('Desativada');
    expect(tela.botao('Reativar Antiga')).toBeUndefined();
    expect(tela.botao('Desativar Antiga')?.disabled).toBe(false);
  });

  it('T49B_ReativandoCategoria_AsOutrasAcoesEsperam_ENaoEnviaDuasVezes', () => {
    const tela = abrir();
    tela.clicar('Reativar Antiga');

    for (const nome of ['Nova categoria', 'Reativar Antiga', 'Renomear Casa', 'Desativar Casa']) {
      expect(tela.botao(nome)?.disabled).toBe(true);
    }
    expect(tela.linhas()).toHaveLength(2);
    tela.responder('POST', `${URL}/20/reativar`, null, 204);
    tela.responder('GET', URL, [{ ...antiga, ativa: true }, casa]);
    expect(tela.botao('Nova categoria')?.disabled).toBe(false);
  });

  it('T49B_ReativacaoDeCategoriaRecusada_MostraAMensagemNaLinha_EDeixaTentarDeNovo', () => {
    const tela = abrir();
    tela.clicar('Reativar Antiga');
    tela.responder('POST', `${URL}/20/reativar`, erro404('Categoria não encontrada.'), 404);

    expect(tela.aviso()).toBe('Categoria não encontrada.');
    expect(tela.foco()).toBe('Fechar');
    expect(tela.linha('Antiga')).toContain('Desativada');

    tela.clicar('Fechar');
    expect(tela.aviso()).toBe('');
    tela.clicar('Reativar Antiga');
    tela.responder('POST', `${URL}/20/reativar`, null, 204);
    tela.responder('GET', URL, [{ ...antiga, ativa: true }, casa]);
    expect(tela.texto()).toContain('Categoria "Antiga" reativada.');
  });

  it('T49B_DesativarCategoria_AvisaQuePodeSerReativada', () => {
    const tela = abrir();
    tela.clicar('Desativar Casa');

    expect(tela.texto()).toContain('Você pode reativá-la depois.');
    expect(tela.texto()).not.toContain('não permite reativar');
  });
});
