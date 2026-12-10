using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;

namespace Financeiro.Application.Entradas;

/// <summary>RF-09, RN-14 e PA-06: criar, listar, editar e excluir entradas, sem recorrência (D-30).</summary>
public sealed class EntradaService(IEntradaRepository repository)
{
    public const string NaoEncontradaMessage = "Entrada não encontrada.";

    /// <summary>D-30: filtros opcionais que valem juntos; o mês exige o ano. Sem nada no filtro, lista vazia (B-08).</summary>
    public async Task<IReadOnlyList<EntradaResponse>> ListarAsync(
        int? ano, int? mes, Pessoa? pessoa, CancellationToken cancellationToken = default)
    {
        var erros = new Dictionary<string, string[]>();
        if (ano is < 1 or > 9999)
        {
            erros["ano"] = ["O ano deve estar entre 1 e 9999."];
        }

        if (mes is < 1 or > 12)
        {
            erros["mes"] = ["O mês deve estar entre 1 e 12."];
        }
        else if (mes is not null && ano is null)
        {
            erros["ano"] = ["Informe o ano junto com o mês."];
        }

        if (pessoa is not null && !Enum.IsDefined(pessoa.Value))
        {
            erros["pessoa"] = ["A pessoa deve ser Ari ou Asafe."];
        }

        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }

        var (de, ate) = Periodo(ano, mes);
        var entradas = await repository.ListAsync(de, ate, pessoa, cancellationToken);
        return entradas.Select(EntradaResponse.De).ToList();
    }

    public async Task<EntradaResponse> CriarAsync(EntradaRequest request, CancellationToken cancellationToken = default)
    {
        ValidarObrigatorios(request);

        var entrada = Entrada.Criar(
            request.Data!.Value, request.Tipo!.Value, request.Valor!.Value, request.Pessoa!.Value, request.Descricao);
        await repository.AddAsync(entrada, cancellationToken);
        return EntradaResponse.De(entrada);
    }

    /// <summary>D-30: não é bloqueado por saldo negativo (RN-19 vale só para saída, depósito e transferência).</summary>
    public async Task<EntradaResponse> EditarAsync(int id, EntradaRequest request, CancellationToken cancellationToken = default)
    {
        ValidarObrigatorios(request);

        var entrada = await ObterAsync(id, cancellationToken);
        entrada.Editar(request.Data!.Value, request.Tipo!.Value, request.Valor!.Value, request.Pessoa!.Value, request.Descricao);
        await repository.UpdateAsync(entrada, cancellationToken);
        return EntradaResponse.De(entrada);
    }

    public async Task ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        var entrada = await ObterAsync(id, cancellationToken);
        await repository.DeleteAsync(entrada, cancellationToken);
    }

    private async Task<Entrada> ObterAsync(int id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException(NaoEncontradaMessage);

    /// <summary>Ano inteiro, um mês do ano, ou sem limite de data (C-28: o ano é sempre parâmetro).</summary>
    private static (DateOnly? De, DateOnly? Ate) Periodo(int? ano, int? mes)
    {
        if (ano is null)
        {
            return (null, null);
        }

        if (mes is null)
        {
            return (new DateOnly(ano.Value, 1, 1), new DateOnly(ano.Value, 12, 31));
        }

        var inicio = new DateOnly(ano.Value, mes.Value, 1);
        return (inicio, inicio.AddDays(DateTime.DaysInMonth(ano.Value, mes.Value) - 1));
    }

    private static void ValidarObrigatorios(EntradaRequest request)
    {
        var campos = new (string Campo, bool Faltando, string Mensagem)[]
        {
            ("data", request.Data is null, "Informe a data."),
            ("tipo", request.Tipo is null, "Informe o tipo da entrada."),
            ("valor", request.Valor is null, "Informe o valor."),
            ("pessoa", request.Pessoa is null, "Informe a pessoa."),
        };

        var erros = campos.Where(c => c.Faltando).ToDictionary(c => c.Campo, c => new[] { c.Mensagem });
        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }
    }
}
