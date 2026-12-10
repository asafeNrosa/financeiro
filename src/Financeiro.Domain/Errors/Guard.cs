namespace Financeiro.Domain.Errors;

internal static class Guard
{
    /// <summary>B-03: valor zero ou negativo em um lançamento é recusado.</summary>
    public static decimal ValorPositivo(decimal valor, string campo = "valor")
    {
        if (valor <= 0)
        {
            throw new DomainException(campo, "O valor deve ser maior que zero.");
        }

        return valor;
    }

    public static decimal NaoNegativo(decimal valor, string campo)
    {
        if (valor < 0)
        {
            throw new DomainException(campo, "O valor não pode ser negativo.");
        }

        return valor;
    }

    public static int? DiaDoMes(int? dia, string campo)
    {
        if (dia is < 1 or > 31)
        {
            throw new DomainException(campo, "O dia deve estar entre 1 e 31.");
        }

        return dia;
    }

    /// <summary>D-09: mês de referência de fatura é guardado como o primeiro dia do mês.</summary>
    public static DateOnly PrimeiroDiaDoMes(DateOnly data, string campo)
    {
        if (data.Day != 1)
        {
            throw new DomainException(campo, "O mês de referência deve ser o primeiro dia do mês.");
        }

        return data;
    }

    /// <summary>Texto obrigatório: tira os espaços das pontas e limita o tamanho.</summary>
    public static string TextoObrigatorio(string? texto, string campo, int tamanhoMaximo, string rotulo)
    {
        var limpo = texto?.Trim();
        if (string.IsNullOrEmpty(limpo))
        {
            throw new DomainException(campo, $"{rotulo} é obrigatório.");
        }

        if (limpo.Length > tamanhoMaximo)
        {
            throw new DomainException(campo, $"{rotulo} deve ter no máximo {tamanhoMaximo} caracteres.");
        }

        return limpo;
    }
}
