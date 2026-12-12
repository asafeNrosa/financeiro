using Financeiro.Application.Errors;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Saidas;

/// <summary>RF-08, RN-17 e B-12: marcar conta fixa como paga (D-36).</summary>
public sealed partial class SaidaService
{
    public const string DataPagamentoObrigatoriaMessage = "Informe a data do pagamento.";

    /// <summary>
    /// D-36: marca a conta fixa <paramref name="id"/> como paga na data informada. Não muda nenhum saldo (D-12, PA-12);
    /// as recusas (422) vêm de <see cref="Saida.MarcarComoPaga"/>. Devolve a saída como ficou.
    /// </summary>
    public async Task<SaidaResponse> MarcarComoPagaAsync(
        int id, PagarSaidaRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var saida = await ObterAsync(id, cancellationToken);
        var dataPagamento = request.DataPagamento
            ?? throw new ValidationException("dataPagamento", DataPagamentoObrigatoriaMessage);

        saida.MarcarComoPaga(dataPagamento);
        await saidas.UpdateAsync(saida, cancellationToken);

        var cofrinho = saida.CofrinhoId is { } cofrinhoId
            ? await cofrinhos.GetByIdAsync(cofrinhoId, cancellationToken)
            : null;
        return SaidaResponse.De(saida, ResponsavelResolver.Resolver(saida, cofrinho));
    }
}
