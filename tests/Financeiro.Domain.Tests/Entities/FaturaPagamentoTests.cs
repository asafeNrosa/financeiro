using Financeiro.Domain.Entities;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

public class FaturaPagamentoTests
{
    [Fact]
    public void D11_FaturaPagamento_ComMesReferenciaNoPrimeiroDia_EhAceito()
    {
        var pagamento = FaturaPagamento.Criar(1, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 10));

        Assert.Equal(1, pagamento.CartaoId);
        Assert.Equal(new DateOnly(2027, 3, 1), pagamento.MesReferencia);
        Assert.Equal(new DateOnly(2027, 3, 10), pagamento.DataPagamento);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(15)]
    [InlineData(31)]
    public void D11_FaturaPagamento_ComMesReferenciaForaDoPrimeiroDia_EhRecusado(int dia)
    {
        var erro = Assert.Throws<DomainException>(() =>
            FaturaPagamento.Criar(1, new DateOnly(2027, 3, dia), new DateOnly(2027, 3, 10)));

        Assert.Equal("mesReferencia", erro.Campo);
        Assert.Equal("O mês de referência deve ser o primeiro dia do mês.", erro.Message);
    }
}
