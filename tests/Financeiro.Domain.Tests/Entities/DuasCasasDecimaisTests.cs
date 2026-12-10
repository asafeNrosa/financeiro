using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>D-29: dinheiro com mais de 2 casas decimais é recusado (400), e não arredondado em silêncio pelo banco.</summary>
public class DuasCasasDecimaisTests
{
    private static readonly DateOnly Dia = new(2027, 3, 10);

    public static TheoryData<decimal> ValoresComMaisDeDuasCasas => new() { 10.005m, 0.001m, 1234.567m, 99.9999m };

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void T22_Saida_ComMaisDeDuasCasas_EhRecusada(decimal valor)
    {
        AssertMaisDeDuasCasas("valor", () => Saida.Criar(Dia, 1, "Mercado", valor, FormaPagamento.Pix, Pessoa.Ari));
        AssertMaisDeDuasCasas("valor", () => Saida.CriarPagaComCofrinho(
            Dia, 1, "Mercado", valor, Cofrinho.Criar("Viagem", TitularCofrinho.Ari, null, 0m, 0m)));
    }

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void T22_Entrada_ComMaisDeDuasCasas_EhRecusadaAoCriarEAoEditar(decimal valor)
    {
        AssertMaisDeDuasCasas("valor", () => Entrada.Criar(Dia, TipoEntrada.SalarioFixo, valor, Pessoa.Asafe));

        var entrada = Entrada.Criar(Dia, TipoEntrada.SalarioFixo, 100m, Pessoa.Asafe);
        AssertMaisDeDuasCasas("valor", () => entrada.Editar(Dia, TipoEntrada.SalarioFixo, valor, Pessoa.Asafe, null));
        Assert.Equal(100m, entrada.Valor);
    }

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void T22_DepositoCofrinho_ComMaisDeDuasCasas_EhRecusado(decimal valor) =>
        AssertMaisDeDuasCasas("valor", () => DepositoCofrinho.Criar(Dia, valor, 1, Pessoa.Ari));

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void T22_Transferencia_ComMaisDeDuasCasas_EhRecusada(decimal valor)
    {
        AssertMaisDeDuasCasas("valor", () => Transferencia.Criar(Dia, valor, "Acerto", SentidoTransferencia.AsafeParaAri));
        AssertMaisDeDuasCasas("valor", () => Transferencia.Criar(Dia, valor, "Acerto", Pessoa.Ari, Pessoa.Asafe));
    }

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void T22_SerieSaida_ComMaisDeDuasCasas_EhRecusada(decimal valor) =>
        AssertMaisDeDuasCasas("valor", () => SerieSaida.Criar(TipoSerie.Parcelada, "Mecânica carro", 1, valor,
            FormaPagamento.Pix, Pessoa.Asafe, null, 10, new DateOnly(2027, 1, 1), totalParcelas: 5));

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void T22_Cofrinho_SaldoInicialEMetaComMaisDeDuasCasas_SaoRecusados(decimal valor)
    {
        AssertMaisDeDuasCasas("saldoInicial", () => Cofrinho.Criar("Viagem", TitularCofrinho.Ari, null, valor, 0m));
        AssertMaisDeDuasCasas("meta", () => Cofrinho.Criar("Viagem", TitularCofrinho.Ari, null, 0m, valor));

        var cofrinho = Cofrinho.Criar("Viagem", TitularCofrinho.Ari, null, 0m, 500m);
        AssertMaisDeDuasCasas("meta", () => cofrinho.Editar("Viagem", TitularCofrinho.Ari, null, valor));
        Assert.Equal(500m, cofrinho.Meta);
    }

    [Theory]
    [MemberData(nameof(ValoresComMaisDeDuasCasas))]
    public void T22_Configuracao_SaldosIniciaisComMaisDeDuasCasas_SaoRecusados(decimal valor)
    {
        AssertMaisDeDuasCasas("saldoInicialContaAri", () => Configuracao.Criar(2027, valor, 0m));
        AssertMaisDeDuasCasas("saldoInicialContaAsafe", () => Configuracao.Criar(2027, 0m, valor));

        var configuracao = Configuracao.Criar(2027, 100m, 200m);
        AssertMaisDeDuasCasas("saldoInicialContaAri", () => configuracao.InformarSaldosIniciais(2027, valor, 0m));
        AssertMaisDeDuasCasas("saldoInicialContaAsafe", () => configuracao.InformarSaldosIniciais(2027, 0m, valor));
        Assert.Equal(100m, configuracao.SaldoInicialContaAri);
        Assert.Equal(200m, configuracao.SaldoInicialContaAsafe);
    }

    [Fact]
    public void T22_DinheiroComAteDuasCasas_OuZerosAMais_EhAceito()
    {
        Assert.Equal(10.01m, Saida.Criar(Dia, 1, "Mercado", 10.01m, FormaPagamento.Pix, Pessoa.Ari).Valor);
        Assert.Equal(10.1m, Entrada.Criar(Dia, TipoEntrada.Outros, 10.100m, Pessoa.Ari).Valor);
        Assert.Equal(0.01m, DepositoCofrinho.Criar(Dia, 0.01m, 1, Pessoa.Ari).Valor);
        Assert.Equal(300.5m, Transferencia.Criar(Dia, 300.5m, "Acerto", SentidoTransferencia.AsafeParaAri).Valor);
        Assert.Equal(99.90m, SerieSaida.Criar(TipoSerie.Recorrente, "Internet", 1, 99.9000m, FormaPagamento.Debito,
            Pessoa.Ari, null, 5, new DateOnly(2027, 1, 1)).Valor);
        var cofrinho = Cofrinho.Criar("Viagem", TitularCofrinho.Ari, null, 1234.56m, 0.000m);
        Assert.Equal(1234.56m, cofrinho.SaldoInicial);
        Assert.Equal(0m, cofrinho.Meta);
        Assert.Equal(0.99m, Configuracao.Criar(2027, 0.99m, 0m).SaldoInicialContaAri);
    }

    [Fact]
    public void T22_ValorNegativoComMaisDeDuasCasas_RecebeOErroDoSinalPrimeiro()
    {
        var erro = Assert.Throws<DomainException>(() => Entrada.Criar(Dia, TipoEntrada.Outros, -0.001m, Pessoa.Ari));

        Assert.Equal("O valor deve ser maior que zero.", erro.Message);
    }

    private static void AssertMaisDeDuasCasas(string campo, Action criar)
    {
        var erro = Assert.Throws<DomainException>(criar);

        Assert.Equal(campo, erro.Campo);
        Assert.Equal("O valor deve ter no máximo 2 casas decimais.", erro.Message);
    }
}
