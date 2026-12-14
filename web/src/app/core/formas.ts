import { Cartao, Cofrinho, PESSOAS, nomeDaPessoa } from './cadastros-api';
import { FORMA, Saida } from './lancamentos-api';

/** Uma linha da lista de formas: a forma e, quando ela já define, a pessoa ou o cofrinho (RF-02). */
export interface OpcaoDeForma {
  nome: string;
  forma: number;
  pessoa?: number;
  cofrinho?: Cofrinho;
}

const porPessoa = (nome: string, forma: number): OpcaoDeForma[] =>
  PESSOAS.map((pessoa) => ({ nome: `${nome} ${pessoa.nome}`, forma, pessoa: pessoa.valor }));

/** Todas as formas, menos os cofrinhos, que vêm do cadastro. */
export const FORMAS: readonly OpcaoDeForma[] = [
  ...porPessoa('PIX', FORMA.pix),
  ...porPessoa('Débito', FORMA.debito),
  { nome: 'Crédito', forma: FORMA.credito },
  ...porPessoa('VR', FORMA.vr),
  ...porPessoa('VT', FORMA.vt),
  { nome: 'Dinheiro', forma: FORMA.dinheiro },
  { nome: 'Boleto / Débito automático', forma: FORMA.boleto },
  { nome: 'A definir', forma: FORMA.aDefinir },
];

export function formaDoCofrinho(cofrinho: Cofrinho): OpcaoDeForma {
  return { nome: cofrinho.nome, forma: FORMA.cofrinho, cofrinho };
}

type PagamentoDaSaida = Pick<Saida, 'forma' | 'pessoa' | 'cartaoId' | 'cofrinhoId'>;

/** A opção da lista que corresponde a uma saída gravada. */
export function acharForma(
  saida: PagamentoDaSaida,
  cofrinhos: readonly OpcaoDeForma[],
): OpcaoDeForma | null {
  const achada =
    saida.forma === FORMA.cofrinho
      ? cofrinhos.find((opcao) => opcao.cofrinho?.id === saida.cofrinhoId)
      : FORMAS.find(
          (opcao) =>
            opcao.forma === saida.forma && (!opcao.pessoa || opcao.pessoa === saida.pessoa),
        );
  return achada ?? null;
}

/** Forma de uma saída gravada, com o nome do cartão ou do cofrinho. */
export function descreverForma(
  saida: PagamentoDaSaida,
  cartoes: readonly Cartao[],
  cofrinhos: readonly Cofrinho[],
): string {
  const nome = acharForma(saida, cofrinhos.map(formaDoCofrinho))?.nome ?? '';
  const cartao = cartoes.find((item) => item.id === saida.cartaoId);
  return cartao ? `${nome}: ${cartao.nome} (${nomeDaPessoa(cartao.pessoa)})` : nome;
}
