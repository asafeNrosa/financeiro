using Financeiro.Domain;

namespace Financeiro.Infrastructure;

/// <summary>
/// Relógio real: devolve a data de hoje no fuso America/Sao_Paulo (C-11, C-30).
/// </summary>
public sealed class SystemClock : IClock
{
    public const string TimeZoneId = "America/Sao_Paulo";

    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    public DateOnly Hoje()
    {
        var agora = TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, SaoPaulo);
        return DateOnly.FromDateTime(agora.DateTime);
    }
}
