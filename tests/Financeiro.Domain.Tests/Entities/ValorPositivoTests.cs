using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>B-03: valor zero ou negativo em um lançamento é recusado.</summary>
public class ValorPositivoTests
{
    private static readonly DateOnly Dia = new(2027, 3, 10);

    public static TheoryData<decimal> ValoresInvalidos => new() { 0m, -0.01m, -100m };

    [Theory]
    [MemberData(nameof(ValoresInvalidos))]
    public void B03_Saida_ComValorZeroOuNegativo_EhRecusada(decimal valor)
    {
        var erro = Assert.Throws<DomainException>(() =>
            Saida.Criar(Dia, 1, "Mercado", valor, FormaPagamento.Pix, Pessoa.Ari));

        AssertErroDeValor(erro);
    }

    [Theory]
    [MemberData(nameof(ValoresInvalidos))]
    public void B03_Entrada_ComValorZeroOuNegativo_EhRecusada(decimal valor)
    {
        var erro = Assert.Throws<DomainException>(() =>
            Entrada.Criar(Dia, TipoEntrada.SalarioFixo, valor, Pessoa.Asafe));

        AssertErroDeValor(erro);
    }

    [Theory]
    [MemberData(nameof(ValoresInvalidos))]
    public void B03_DepositoCofrinho_ComValorZeroOuNegativo_EhRecusado(decimal valor)
    {
        var erro = Assert.Throws<DomainException>(() =>
            DepositoCofrinho.Criar(Dia, valor, 1, Pessoa.Ari));

        AssertErroDeValor(erro);
    }

    [Theory]
    [MemberData(nameof(ValoresInvalidos))]
    public void B03_Transferencia_ComValorZeroOuNegativo_EhRecusada(decimal valor)
    {
        var erro = Assert.Throws<DomainException>(() =>
            Transferencia.Criar(Dia, valor, "Acerto", SentidoTransferencia.AsafeParaAri));

        AssertErroDeValor(erro);
    }

    [Theory]
    [MemberData(nameof(ValoresInvalidos))]
    public void B03_SerieSaida_ComValorZeroOuNegativo_EhRecusada(decimal valor)
    {
        var erro = Assert.Throws<DomainException>(() =>
            SerieSaida.Criar(TipoSerie.Parcelada, "Mecânica carro", 1, valor, FormaPagamento.Pix,
                Pessoa.Asafe, null, 10, new DateOnly(2027, 1, 1), totalParcelas: 5));

        AssertErroDeValor(erro);
    }

    [Fact]
    public void B03_Lancamentos_ComValorPositivo_GuardamOValorExatoEmDecimal()
    {
        Assert.Equal(612.50m, Saida.Criar(Dia, 1, "Mecânica carro", 612.50m, FormaPagamento.Pix, Pessoa.Asafe).Valor);
        Assert.Equal(0.01m, Entrada.Criar(Dia, TipoEntrada.Outros, 0.01m, Pessoa.Ari).Valor);
        Assert.Equal(200m, DepositoCofrinho.Criar(Dia, 200m, 1, Pessoa.Ari).Valor);
        Assert.Equal(300m, Transferencia.Criar(Dia, 300m, "Acerto", SentidoTransferencia.AsafeParaAri).Valor);
        Assert.Equal(99.90m, SerieSaida.Criar(TipoSerie.Recorrente, "Internet", 1, 99.90m, FormaPagamento.Debito,
            Pessoa.Ari, null, 5, new DateOnly(2027, 1, 1)).Valor);
    }

    [Fact]
    public void C10_ValoresMonetarios_SaoDecimal()
    {
        var tiposComDinheiro = new[]
        {
            typeof(Saida), typeof(Entrada), typeof(DepositoCofrinho), typeof(Transferencia),
            typeof(SerieSaida), typeof(Cofrinho),
        };

        var propriedadesComPontoFlutuante = tiposComDinheiro
            .SelectMany(t => t.GetProperties())
            .Where(p => p.PropertyType == typeof(double) || p.PropertyType == typeof(float)
                || p.PropertyType == typeof(double?) || p.PropertyType == typeof(float?))
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}");

        Assert.Empty(propriedadesComPontoFlutuante);
        Assert.Equal(typeof(decimal), typeof(Saida).GetProperty(nameof(Saida.Valor))!.PropertyType);
    }

    private static void AssertErroDeValor(DomainException erro)
    {
        Assert.Equal("valor", erro.Campo);
        Assert.Equal("O valor deve ser maior que zero.", erro.Message);
    }
}
