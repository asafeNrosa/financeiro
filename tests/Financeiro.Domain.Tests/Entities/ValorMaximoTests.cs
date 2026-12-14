using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

/// <summary>D-66: todo campo de dinheiro aceita até R$ 999.999.999.999,99; acima disso é recusado (400).</summary>
public class ValorMaximoTests
{
    private const decimal Maximo = 999_999_999_999.99m;

    private static readonly DateOnly Dia = new(2027, 3, 10);

    public static TheoryData<decimal> ValoresAcimaDoMaximo => new() { Maximo + 0.01m, 1e17m, decimal.MaxValue };

    [Fact]
    public void T49A_ValorNoLimite_EhAceitoEmTodosOsCamposDeDinheiro()
    {
        Assert.Equal(Maximo, CriarSaida(Maximo).Valor);
        Assert.Equal(Maximo, CriarEntrada(Maximo).Valor);
        Assert.Equal(Maximo, DepositoCofrinho.Criar(Dia, Maximo, 1, Pessoa.Ari).Valor);
        Assert.Equal(Maximo, CriarTransferencia(Maximo).Valor);
        Assert.Equal(Maximo, CriarSerie(Maximo).Valor);

        var cofrinho = CriarCofrinho(Maximo, Maximo);
        Assert.Equal((Maximo, Maximo), (cofrinho.SaldoInicial, cofrinho.Meta));

        var configuracao = Configuracao.Criar(2027, Maximo, Maximo);
        Assert.Equal((Maximo, Maximo), (configuracao.SaldoInicialContaAri, configuracao.SaldoInicialContaAsafe));
    }

    [Theory]
    [MemberData(nameof(ValoresAcimaDoMaximo))]
    public void T49A_ValorAcimaDoMaximo_EhRecusadoAoCriar(decimal valor)
    {
        AssertAcimaDoMaximo("valor", () => CriarSaida(valor));
        AssertAcimaDoMaximo("valor", () => CriarEntrada(valor));
        AssertAcimaDoMaximo("valor", () => DepositoCofrinho.Criar(Dia, valor, 1, Pessoa.Ari));
        AssertAcimaDoMaximo("valor", () => CriarTransferencia(valor));
        AssertAcimaDoMaximo("valor", () => CriarSerie(valor));
        AssertAcimaDoMaximo("saldoInicial", () => CriarCofrinho(valor, 0m));
        AssertAcimaDoMaximo("meta", () => CriarCofrinho(0m, valor));
        AssertAcimaDoMaximo("saldoInicialContaAri", () => Configuracao.Criar(2027, valor, 0m));
        AssertAcimaDoMaximo("saldoInicialContaAsafe", () => Configuracao.Criar(2027, 0m, valor));
    }

    [Theory]
    [MemberData(nameof(ValoresAcimaDoMaximo))]
    public void T49A_ValorAcimaDoMaximo_EhRecusadoAoEditar_ENadaMuda(decimal valor)
    {
        var entrada = CriarEntrada(100m);
        AssertAcimaDoMaximo("valor", () => entrada.Editar(Dia, TipoEntrada.Outros, valor, Pessoa.Ari, null));
        Assert.Equal(100m, entrada.Valor);

        var cofrinho = CriarCofrinho(100m, 500m);
        AssertAcimaDoMaximo("meta", () => cofrinho.Editar("Viagem", TitularCofrinho.Ari, null, valor));
        AssertAcimaDoMaximo("saldoInicial", () => cofrinho.InformarSaldoInicial(valor));
        Assert.Equal((100m, 500m), (cofrinho.SaldoInicial, cofrinho.Meta));

        var configuracao = Configuracao.Criar(2027, 100m, 200m);
        AssertAcimaDoMaximo("saldoInicialContaAri", () => configuracao.InformarSaldosIniciais(2027, valor, 0m));
        AssertAcimaDoMaximo("saldoInicialContaAsafe", () => configuracao.InformarSaldosIniciais(2027, 0m, valor));
        Assert.Equal((100m, 200m), (configuracao.SaldoInicialContaAri, configuracao.SaldoInicialContaAsafe));
    }

    [Fact]
    public void T49A_AcimaDoMaximoComMaisDeDuasCasas_RecebeOErroDasCasasPrimeiro()
    {
        var erro = Assert.Throws<DomainException>(() => CriarEntrada(Maximo + 0.001m));

        Assert.Equal("O valor deve ter no máximo 2 casas decimais.", erro.Message);
    }

    private static Saida CriarSaida(decimal valor) =>
        Saida.Criar(Dia, 1, "Mercado", valor, FormaPagamento.Pix, Pessoa.Ari);

    private static Entrada CriarEntrada(decimal valor) => Entrada.Criar(Dia, TipoEntrada.Outros, valor, Pessoa.Ari);

    private static Transferencia CriarTransferencia(decimal valor) =>
        Transferencia.Criar(Dia, valor, "Acerto", SentidoTransferencia.AsafeParaAri);

    private static SerieSaida CriarSerie(decimal valor) => SerieSaida.Criar(
        TipoSerie.Parcelada, "Mecânica carro", 1, valor, FormaPagamento.Pix, Pessoa.Asafe, null, 10,
        new DateOnly(2027, 1, 1), totalParcelas: 5);

    private static Cofrinho CriarCofrinho(decimal saldoInicial, decimal meta) =>
        Cofrinho.Criar("Viagem", TitularCofrinho.Ari, null, saldoInicial, meta);

    private static void AssertAcimaDoMaximo(string campo, Action gravar)
    {
        var erro = Assert.Throws<DomainException>(gravar);

        Assert.Equal(campo, erro.Campo);
        Assert.Equal("Valor acima do máximo permitido: R$ 999.999.999.999,99.", erro.Message);
    }
}
