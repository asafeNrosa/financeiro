using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Entities;

public sealed class Transferencia
{
    private Transferencia()
    {
    }

    public int Id { get; private set; }
    /// <summary>Auditoria (C-30): preenchido pela Infraestrutura ao gravar.</summary>
    public DateTime CriadoEm { get; private set; }
    public DateOnly Data { get; private set; }
    public decimal Valor { get; private set; }
    public string Descricao { get; private set; } = string.Empty;
    public SentidoTransferencia Sentido { get; private set; }

    public Pessoa Origem => Sentido == SentidoTransferencia.AriParaAsafe ? Pessoa.Ari : Pessoa.Asafe;
    public Pessoa Destino => Sentido == SentidoTransferencia.AriParaAsafe ? Pessoa.Asafe : Pessoa.Ari;

    public static Transferencia Criar(DateOnly data, decimal valor, string descricao, SentidoTransferencia sentido) => new()
    {
        Data = data,
        Valor = Guard.ValorPositivo(valor),
        Descricao = descricao,
        Sentido = sentido,
    };

    /// <summary>B-07: transferência de uma pessoa para ela mesma é recusada.</summary>
    public static Transferencia Criar(DateOnly data, decimal valor, string descricao, Pessoa origem, Pessoa destino)
    {
        if (origem == destino)
        {
            throw new DomainException("destino", "A transferência deve ser entre pessoas diferentes.");
        }

        var sentido = origem == Pessoa.Ari ? SentidoTransferencia.AriParaAsafe : SentidoTransferencia.AsafeParaAri;
        return Criar(data, valor, descricao, sentido);
    }

    /// <summary>
    /// RF-12 e D-40: troca data, valor, descrição e sentido pelos de <paramref name="novosDados"/>, criado por uma das
    /// fábricas (que já validaram os valores e a B-07). Mantém o <c>Id</c> e o <c>CriadoEm</c>.
    /// </summary>
    public void Editar(Transferencia novosDados)
    {
        ArgumentNullException.ThrowIfNull(novosDados);

        Data = novosDados.Data;
        Valor = novosDados.Valor;
        Descricao = novosDados.Descricao;
        Sentido = novosDados.Sentido;
    }
}
