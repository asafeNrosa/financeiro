using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Cartoes;

/// <summary>RF-05 e H-15: listar, criar e editar cartões de crédito (D-28).</summary>
public sealed class CartaoService(ICartaoRepository repository)
{
    public const string NaoEncontradoMessage = "Cartão não encontrado.";
    public const string NomeRepetidoMessage = "Essa pessoa já tem um cartão com esse nome.";
    public const string PessoaComLancamentosMessage =
        "A pessoa do cartão não pode ser trocada porque ele já tem lançamentos.";

    public async Task<IReadOnlyList<CartaoResponse>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var cartoes = await repository.ListAsync(cancellationToken);
        return cartoes.Select(CartaoResponse.De).ToList();
    }

    public async Task<CartaoResponse> CriarAsync(CriarCartaoRequest request, CancellationToken cancellationToken = default)
    {
        ValidarPessoaInformada(request.Pessoa);

        var cartao = Cartao.Criar(request.Nome, request.Pessoa!.Value, request.DiaFechamento, request.DiaVencimento);
        await GarantirNomeUnicoAsync(cartao.Pessoa, cartao.Nome, exceptId: null, cancellationToken);

        await GravarAsync(() => repository.AddAsync(cartao, cancellationToken));
        return CartaoResponse.De(cartao);
    }

    /// <summary>
    /// D-28: os dias novos valem só para compras lançadas depois; nada já gravado é recalculado (D-09, B-13).
    /// Trocar a pessoa de um cartão com lançamentos é recusado (422).
    /// </summary>
    public async Task<CartaoResponse> EditarAsync(int id, EditarCartaoRequest request, CancellationToken cancellationToken = default)
    {
        ValidarPessoaInformada(request.Pessoa);

        var cartao = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException(NaoEncontradoMessage);
        var pessoaAnterior = cartao.Pessoa;
        cartao.Editar(request.Nome, request.Pessoa!.Value, request.DiaFechamento, request.DiaVencimento);

        if (cartao.Pessoa != pessoaAnterior && await repository.HasLancamentosAsync(id, cancellationToken))
        {
            throw new BusinessRuleException(PessoaComLancamentosMessage);
        }

        await GarantirNomeUnicoAsync(cartao.Pessoa, cartao.Nome, id, cancellationToken);

        await GravarAsync(() => repository.UpdateAsync(cartao, cancellationToken));
        return CartaoResponse.De(cartao);
    }

    /// <summary>D-28: cartão sem dono é recusado com 400 (RF-05).</summary>
    private static void ValidarPessoaInformada(Pessoa? pessoa)
    {
        if (pessoa is null)
        {
            throw new ValidationException("pessoa", "Informe a pessoa dona do cartão.");
        }
    }

    private async Task GarantirNomeUnicoAsync(Pessoa pessoa, string nome, int? exceptId, CancellationToken cancellationToken)
    {
        if (await repository.NameExistsAsync(pessoa, nome, exceptId, cancellationToken))
        {
            throw new BusinessRuleException(NomeRepetidoMessage);
        }
    }

    /// <summary>D-28: a violação do índice único (pessoa, nome), por exemplo em gravações simultâneas, vira 422, e não 500.</summary>
    private static async Task GravarAsync(Func<Task> gravar)
    {
        try
        {
            await gravar();
        }
        catch (UniqueConstraintException)
        {
            throw new BusinessRuleException(NomeRepetidoMessage);
        }
    }
}
