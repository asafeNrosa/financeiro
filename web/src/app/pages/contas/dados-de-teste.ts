/** Respostas simuladas da API para os testes de contas e faturas. Dados fictícios (C-23). */
export const CARTOES = [
  { id: 7, nome: 'Nubank', pessoa: 1, diaFechamento: 10, diaVencimento: 17, ativo: true },
  { id: 8, nome: 'Inter', pessoa: 2, diaFechamento: null, diaVencimento: null, ativo: true },
  { id: 9, nome: 'Antigo', pessoa: 2, diaFechamento: 1, diaVencimento: 8, ativo: false },
];

export const CATEGORIAS = [
  { id: 1, nome: 'Casa', ativa: true },
  { id: 2, nome: 'Veículos', ativa: false },
];

const SEM_REFERENCIA = {
  vencimento: null,
  saidaId: null,
  cartaoId: null,
  mesReferencia: null,
  pessoa: null,
  cofrinhoId: null,
};

export const alertaDaConta = (tipo: string, saidaId: number, vencimento: string) => ({
  ...SEM_REFERENCIA,
  tipo,
  mensagem: `Mensagem da API sobre a conta ${saidaId}.`,
  vencimento,
  saidaId,
});

export const alertaDaFatura = (tipo: string, cartaoId: number, mesReferencia: string) => ({
  ...SEM_REFERENCIA,
  tipo,
  mensagem: `Mensagem da API sobre a fatura do cartão ${cartaoId}.`,
  vencimento: mesReferencia.replace(/01$/, '17'),
  cartaoId,
  mesReferencia,
});

export const alertaDeSaldo = {
  ...SEM_REFERENCIA,
  tipo: 'saldo-negativo',
  mensagem: 'O saldo da conta de Asafe está negativo.',
  pessoa: 2,
};
