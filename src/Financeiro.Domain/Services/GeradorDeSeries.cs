using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;

namespace Financeiro.Domain.Services;

/// <summary>
/// RF-07, B-02 e D-08: gera as saídas (<see cref="Saida"/>) de uma série recorrente ou parcelada.
/// <list type="bullet">
/// <item>O valor da série é o valor de cada mês ou de cada parcela; nunca é dividido.</item>
/// <item>Parcelada: gera <c>TotalParcelas</c> saídas, uma por mês a partir do mês de
/// <c>DataInicio</c>, atravessando anos quando preciso (B-02), com <c>NumeroParcela</c> 1, 2, 3...</item>
/// <item>Recorrente (D-08, RN-18): uma saída por mês a partir de <c>DataInicio</c>, até o que vier
/// antes: o mês de <c>DataFim</c> (inclusive) ou dezembro de <c>ateAno</c>.</item>
/// <item><c>aPartirDe</c> indica o primeiro mês a gerar (padrão: mês de <c>DataInicio</c>), para a
/// virada de ano estender recorrentes sem repetir meses.</item>
/// <item>Data e vencimento usam o <c>DiaVencimento</c> da série; dia maior que o último dia do mês
/// vale para o último dia (B-11).</item>
/// <item>Série inativa não gera nada.</item>
/// <item>Série paga com cofrinho (D-34): cada saída é criada com <see cref="Saida.CriarPagaComCofrinho"/>, com o
/// <c>cofrinho</c> da série, que é obrigatório nesse caso.</item>
/// </list>
/// Não calcula fatura de cartão (isso é feito pela Aplicação ao gravar).
/// </summary>
public static class GeradorDeSeries
{
    public static IReadOnlyList<Saida> Gerar(SerieSaida serie, int ateAno, DateOnly? aPartirDe = null, Cofrinho? cofrinho = null)
    {
        ArgumentNullException.ThrowIfNull(serie);
        ValidarCofrinho(serie, cofrinho);

        if (!serie.Ativa)
        {
            return [];
        }

        var primeiroMesDaSerie = PrimeiroDiaDoMes(serie.DataInicio);
        var ultimoMes = UltimoMes(serie, primeiroMesDaSerie, ateAno);

        var primeiroMes = aPartirDe is { } inicioPedido && PrimeiroDiaDoMes(inicioPedido) > primeiroMesDaSerie
            ? PrimeiroDiaDoMes(inicioPedido)
            : primeiroMesDaSerie;

        var saidas = new List<Saida>();

        for (var mes = primeiroMes; mes <= ultimoMes; mes = mes.AddMonths(1))
        {
            int? numeroParcela = serie.Tipo == TipoSerie.Parcelada
                ? MesesEntre(primeiroMesDaSerie, mes) + 1
                : null;

            saidas.Add(CriarSaida(serie, DiaNoMes(mes, serie.DiaVencimento), numeroParcela, cofrinho));
        }

        return saidas;
    }

    private static DateOnly UltimoMes(SerieSaida serie, DateOnly primeiroMesDaSerie, int ateAno) =>
        serie.Tipo switch
        {
            TipoSerie.Parcelada => primeiroMesDaSerie.AddMonths(TotalParcelasValido(serie) - 1),
            TipoSerie.Recorrente when serie.DataFim is { } dataFim
                && PrimeiroDiaDoMes(dataFim) < new DateOnly(ateAno, 12, 1) => PrimeiroDiaDoMes(dataFim),
            TipoSerie.Recorrente => new DateOnly(ateAno, 12, 1),
            _ => throw new DomainException("tipo", "Tipo de série desconhecido."),
        };

    private static int TotalParcelasValido(SerieSaida serie) =>
        serie.TotalParcelas is { } total && total >= 1
            ? total
            : throw new DomainException("totalParcelas", "Informe o número de parcelas (pelo menos 1).");

    /// <summary>D-34: na forma Cofrinho, o cofrinho informado tem de ser o da série.</summary>
    private static void ValidarCofrinho(SerieSaida serie, Cofrinho? cofrinho)
    {
        if (serie.Forma == FormaPagamento.Cofrinho && (cofrinho is null || cofrinho.Id != serie.CofrinhoId))
        {
            throw new DomainException("cofrinhoId", "Informe o cofrinho da série para gerar as saídas pagas com ele.");
        }
    }

    private static Saida CriarSaida(SerieSaida serie, DateOnly data, int? numeroParcela, Cofrinho? cofrinho) =>
        serie.Forma == FormaPagamento.Cofrinho
            ? Saida.CriarPagaComCofrinho(
                data,
                serie.CategoriaId,
                serie.Descricao,
                serie.Valor,
                cofrinho!,
                serie.PessoaCofrinhoCompartilhado,
                vencimento: data,
                serieId: serie.Id,
                numeroParcela: numeroParcela)
            : Saida.Criar(
                data,
                serie.CategoriaId,
                serie.Descricao,
                serie.Valor,
                serie.Forma,
                pessoa: serie.Pessoa,
                cartaoId: serie.CartaoId,
                vencimento: data,
                serieId: serie.Id,
                numeroParcela: numeroParcela);

    private static DateOnly PrimeiroDiaDoMes(DateOnly data) => new(data.Year, data.Month, 1);

    private static int MesesEntre(DateOnly inicio, DateOnly fim) =>
        (fim.Year - inicio.Year) * 12 + fim.Month - inicio.Month;

    /// <summary>B-11: o dia vale para o último dia do mês quando o mês é mais curto.</summary>
    private static DateOnly DiaNoMes(DateOnly primeiroDiaDoMes, int dia)
    {
        var ultimoDia = DateTime.DaysInMonth(primeiroDiaDoMes.Year, primeiroDiaDoMes.Month);
        return new DateOnly(primeiroDiaDoMes.Year, primeiroDiaDoMes.Month, Math.Min(dia, ultimoDia));
    }
}
