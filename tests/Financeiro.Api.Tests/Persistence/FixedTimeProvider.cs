namespace Financeiro.Api.Tests.Persistence;

/// <summary>Relógio fixo para os testes de <c>CriadoEm</c> (C-30).</summary>
internal sealed class FixedTimeProvider(DateTimeOffset agora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => agora;
}
