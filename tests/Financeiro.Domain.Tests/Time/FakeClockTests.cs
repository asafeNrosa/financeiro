using Financeiro.Domain.Tests.Fakes;

namespace Financeiro.Domain.Tests.Time;

public class FakeClockTests
{
    [Fact]
    public void T02_FakeClock_DevolveADataConfigurada()
    {
        IClock clock = new FakeClock(new DateOnly(2027, 3, 15));

        Assert.Equal(new DateOnly(2027, 3, 15), clock.Hoje());
    }

    [Fact]
    public void T02_FakeClock_DevolveANovaDataQuandoReconfigurado()
    {
        var clock = new FakeClock(new DateOnly(2027, 3, 15));

        clock.Today = new DateOnly(2028, 1, 1);

        Assert.Equal(new DateOnly(2028, 1, 1), clock.Hoje());
    }
}
