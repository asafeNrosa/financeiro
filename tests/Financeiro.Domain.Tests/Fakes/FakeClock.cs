namespace Financeiro.Domain.Tests.Fakes;

/// <summary>
/// Relógio de teste com a data configurável (C-30).
/// </summary>
public sealed class FakeClock(DateOnly hoje) : IClock
{
    public DateOnly Today { get; set; } = hoje;

    public DateOnly Hoje() => Today;
}
