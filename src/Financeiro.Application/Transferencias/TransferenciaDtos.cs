using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Transferencias;

/// <summary>Corpo do <c>POST /transferencias</c> e do <c>PUT /transferencias/{id}</c>: todos os campos obrigatórios (D-40).</summary>
public sealed record TransferenciaRequest(
    DateOnly? Data,
    decimal? Valor,
    string? Descricao,
    Pessoa? Origem,
    Pessoa? Destino);

/// <summary>Transferência devolvida pela API (D-40). Origem e destino vêm do <see cref="Sentido"/>.</summary>
public sealed record TransferenciaResponse(
    int Id,
    DateOnly Data,
    decimal Valor,
    string Descricao,
    SentidoTransferencia Sentido,
    Pessoa Origem,
    Pessoa Destino)
{
    public static TransferenciaResponse De(Transferencia transferencia) => new(
        transferencia.Id,
        transferencia.Data,
        transferencia.Valor,
        transferencia.Descricao,
        transferencia.Sentido,
        transferencia.Origem,
        transferencia.Destino);
}
