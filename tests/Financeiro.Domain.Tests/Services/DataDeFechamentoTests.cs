using Financeiro.Domain.Entities;
using Financeiro.Domain.Errors;
using Financeiro.Domain.Services;

namespace Financeiro.Domain.Tests.Services;

/// <summary>T-29 e D-41: data de fechamento da fatura e correção da data de pagamento.</summary>
public class DataDeFechamentoTests
{
    [Fact]
    public void RF18_DataDeFechamento_UsaODiaDoCartaoNoMesDeReferencia()
    {
        Assert.Equal(new DateOnly(2027, 3, 10), FaturaCalculator.DataDeFechamento(new DateOnly(2027, 3, 1), 10, 17));
    }

    /// <summary>B-11: dia maior que o último dia do mês vale para o último dia.</summary>
    [Theory]
    [InlineData(2027, 2, 28)]
    [InlineData(2028, 2, 29)]
    [InlineData(2027, 4, 30)]
    public void RF18_DataDeFechamento_ComDia31_AjustaParaOFimDoMes(int ano, int mes, int diaEsperado)
    {
        Assert.Equal(new DateOnly(ano, mes, diaEsperado), FaturaCalculator.DataDeFechamento(new DateOnly(ano, mes, 1), 31, 5));
    }

    /// <summary>D-10: cartão sem os dois dias não tem fechamento.</summary>
    [Theory]
    [InlineData(null, null)]
    [InlineData(10, null)]
    [InlineData(null, 17)]
    public void RF18_DataDeFechamento_SemOsDoisDias_EhNula(int? diaFechamento, int? diaVencimento)
    {
        Assert.Null(FaturaCalculator.DataDeFechamento(new DateOnly(2027, 3, 1), diaFechamento, diaVencimento));
    }

    [Fact]
    public void RF18_DataDeFechamento_ComReferenciaForaDoDia1_EhRecusada()
    {
        Assert.Equal("faturaReferencia",
            Assert.Throws<DomainException>(() => FaturaCalculator.DataDeFechamento(new DateOnly(2027, 3, 2), 10, 17)).Campo);
    }

    [Fact]
    public void D11_AlterarDataPagamento_TrocaSoAData()
    {
        var pagamento = FaturaPagamento.Criar(1, new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 15));

        pagamento.AlterarDataPagamento(new DateOnly(2027, 3, 16));

        Assert.Equal(new DateOnly(2027, 3, 16), pagamento.DataPagamento);
        Assert.Equal(new DateOnly(2027, 3, 1), pagamento.MesReferencia);
        Assert.Equal(1, pagamento.CartaoId);
    }
}
