using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Tests.Entities;

public class TransferenciaTests
{
    private static readonly DateOnly Dia = new(2027, 3, 10);

    [Theory]
    [InlineData(Pessoa.Ari)]
    [InlineData(Pessoa.Asafe)]
    public void B07_TransferenciaParaAMesmaPessoa_EhRecusada(Pessoa pessoa)
    {
        var erro = Assert.Throws<DomainException>(() =>
            Transferencia.Criar(Dia, 100m, "Acerto", pessoa, pessoa));

        Assert.Equal("destino", erro.Campo);
        Assert.Equal("A transferência deve ser entre pessoas diferentes.", erro.Message);
    }

    [Theory]
    [InlineData(Pessoa.Ari, Pessoa.Asafe, SentidoTransferencia.AriParaAsafe)]
    [InlineData(Pessoa.Asafe, Pessoa.Ari, SentidoTransferencia.AsafeParaAri)]
    public void B07_TransferenciaEntrePessoasDiferentes_DefineOSentido(
        Pessoa origem, Pessoa destino, SentidoTransferencia sentidoEsperado)
    {
        var transferencia = Transferencia.Criar(Dia, 300m, "Acerto", origem, destino);

        Assert.Equal(sentidoEsperado, transferencia.Sentido);
        Assert.Equal(origem, transferencia.Origem);
        Assert.Equal(destino, transferencia.Destino);
    }

    /// <summary>RF-12 e D-40: editar troca data, valor, descrição e sentido.</summary>
    [Fact]
    public void RF12_Editar_TrocaDataValorDescricaoESentido()
    {
        var transferencia = Transferencia.Criar(Dia, 300m, "Acerto", Pessoa.Asafe, Pessoa.Ari);
        var novaData = new DateOnly(2027, 4, 2);

        transferencia.Editar(Transferencia.Criar(novaData, 120m, "Aluguel", Pessoa.Ari, Pessoa.Asafe));

        Assert.Equal(novaData, transferencia.Data);
        Assert.Equal(120m, transferencia.Valor);
        Assert.Equal("Aluguel", transferencia.Descricao);
        Assert.Equal(SentidoTransferencia.AriParaAsafe, transferencia.Sentido);
        Assert.Equal(Pessoa.Ari, transferencia.Origem);
        Assert.Equal(Pessoa.Asafe, transferencia.Destino);
    }
}
