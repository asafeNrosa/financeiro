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
}
