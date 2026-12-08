using Financeiro.Infrastructure;

namespace Financeiro.Api.Tests.Infrastructure;

public class SystemClockTests
{
    [Fact]
    public void T02_SystemClock_DevolveADataDeHojeNoFusoDeSaoPaulo()
    {
        var saoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        var clock = new SystemClock();

        // Calcula antes e depois para não falhar se a chamada cruzar a meia-noite.
        var antes = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, saoPaulo).DateTime);
        var hoje = clock.Hoje();
        var depois = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, saoPaulo).DateTime);

        Assert.Contains(hoje, new[] { antes, depois });
    }
}
