using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Transferencias;

/// <summary>
/// RF-11, RF-12, RN-05, RN-19 e B-07: criar, listar, editar e excluir transferências entre Ari e Asafe (T-28, D-40).
/// O sentido e a B-07 vêm da fábrica <see cref="Transferencia.Criar(DateOnly, decimal, string, Pessoa, Pessoa)"/> e o
/// bloqueio de saldo da conta de origem, do <see cref="SaldoGuard"/>. A transferência só move dinheiro entre as contas:
/// o total do casal não muda (CA-03).
/// </summary>
public sealed class TransferenciaService(
    ITransferenciaRepository transferencias,
    IConfiguracaoRepository configuracoes,
    IEntradaRepository entradas,
    ISaidaRepository saidas,
    IDepositoCofrinhoRepository depositos)
{
    public const int DescricaoMaxLength = 200;
    public const string NaoEncontradaMessage = "A transferência informada não existe.";

    /// <summary>D-40. Ordem dos erros: 400 do corpo, 400 do Domínio (B-07, valor) e por fim o <see cref="SaldoGuard"/> (422).</summary>
    public async Task<TransferenciaResponse> CriarAsync(TransferenciaRequest request, CancellationToken cancellationToken = default)
    {
        var transferencia = Montar(request);

        // RN-19 e D-14: a conta de origem, até o fim do mês da transferência e já com ela, não pode ficar negativa.
        SaldoGuard.ValidarTransferencia(transferencia, await MovimentosAsync(cancellationToken));

        await transferencias.AddAsync(transferencia, cancellationToken);
        return TransferenciaResponse.De(transferencia);
    }

    /// <summary>
    /// RF-12 e D-40: edita data, valor, descrição e sentido. Ordem dos erros: 404 do id, 400 do corpo, 400 do Domínio e por
    /// fim o <see cref="SaldoGuard"/> (422) na conta de origem nova, com a versão antiga fora do cálculo. Com erro, nada muda.
    /// </summary>
    public async Task<TransferenciaResponse> EditarAsync(int id, TransferenciaRequest request, CancellationToken cancellationToken = default)
    {
        var transferencia = await ObterAsync(id, cancellationToken);
        var novosDados = Montar(request);

        SaldoGuard.ValidarTransferencia(novosDados, await MovimentosAsync(cancellationToken, transferenciaIgnoradaId: id));

        transferencia.Editar(novosDados);
        await transferencias.UpdateAsync(transferencia, cancellationToken);
        return TransferenciaResponse.De(transferencia);
    }

    /// <summary>
    /// RF-12 e D-40: excluir nunca é bloqueado (sem <see cref="SaldoGuard"/>); se a conta que recebeu ficar negativa,
    /// isso aparece como alerta (RF-19).
    /// </summary>
    public async Task ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        var transferencia = await ObterAsync(id, cancellationToken);
        await transferencias.DeleteAsync(transferencia, cancellationToken);
    }

    /// <summary>D-40: filtros opcionais que valem juntos; o mês exige o ano; a pessoa é a origem; sem nada, lista vazia (B-08).</summary>
    public async Task<IReadOnlyList<TransferenciaResponse>> ListarAsync(
        int? ano,
        int? mes,
        Pessoa? pessoa,
        CancellationToken cancellationToken = default)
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

        LancarSeHouver(erros);

        var (de, ate) = Periodo(ano, mes);
        var lista = await transferencias.ListAsync(de, ate, pessoa, cancellationToken);
        return lista.Select(TransferenciaResponse.De).ToList();
    }

    /// <summary>400 do corpo e do Domínio (D-40): a fábrica define o sentido e recusa a mesma pessoa (B-07) e o valor inválido (D-29).</summary>
    private static Transferencia Montar(TransferenciaRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var descricao = ValidarCorpo(request);
        return Transferencia.Criar(request.Data!.Value, request.Valor!.Value, descricao, request.Origem!.Value, request.Destino!.Value);
    }

    private async Task<Transferencia> ObterAsync(int id, CancellationToken cancellationToken) =>
        await transferencias.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(NaoEncontradaMessage);

    /// <summary>
    /// D-31 e D-40: movimentos que o <see cref="SaldoGuard"/> usa para a conta de origem: os saldos iniciais da configuração
    /// (zero se ainda não informada, RN-21) e todos os movimentos gravados, de qualquer data (D-05).
    /// Na edição, <paramref name="transferenciaIgnoradaId"/> tira a versão antiga da transferência do cálculo.
    /// </summary>
    private async Task<MovimentosRegistrados> MovimentosAsync(CancellationToken cancellationToken, int? transferenciaIgnoradaId = null)
    {
        var todasAsTransferencias = await transferencias.ListAsync(cancellationToken);
        var configuracao = await configuracoes.GetAsync(cancellationToken);
        return new MovimentosRegistrados(
            configuracao?.SaldoInicialContaAri ?? 0m,
            configuracao?.SaldoInicialContaAsafe ?? 0m,
            await entradas.ListAsync(null, null, null, cancellationToken),
            await saidas.ListAsync(cancellationToken: cancellationToken),
            await depositos.ListAsync(cancellationToken),
            transferenciaIgnoradaId is { } ignorada
                ? todasAsTransferencias.Where(t => t.Id != ignorada).ToList()
                : todasAsTransferencias);
    }

    /// <summary>400 do corpo (D-40): obrigatórios, pessoas válidas e descrição sem espaços nas pontas e até 200 caracteres.</summary>
    private static string ValidarCorpo(TransferenciaRequest request)
    {
        var erros = new Dictionary<string, string[]>();
        if (request.Data is null)
        {
            erros["data"] = ["Informe a data."];
        }

        if (request.Valor is null)
        {
            erros["valor"] = ["Informe o valor."];
        }

        var descricao = request.Descricao?.Trim();
        if (string.IsNullOrEmpty(descricao))
        {
            erros["descricao"] = ["A descrição é obrigatória."];
        }
        else if (descricao.Length > DescricaoMaxLength)
        {
            erros["descricao"] = [$"A descrição deve ter no máximo {DescricaoMaxLength} caracteres."];
        }

        ValidarPessoa(request.Origem, "origem", "Informe quem envia (origem).", erros);
        ValidarPessoa(request.Destino, "destino", "Informe quem recebe (destino).", erros);

        LancarSeHouver(erros);
        return descricao!;
    }

    private static void ValidarPessoa(Pessoa? pessoa, string campo, string obrigatoria, Dictionary<string, string[]> erros)
    {
        if (pessoa is null)
        {
            erros[campo] = [obrigatoria];
        }
        else if (!Enum.IsDefined(pessoa.Value))
        {
            erros[campo] = ["A pessoa deve ser Ari ou Asafe."];
        }
    }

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

    private static void LancarSeHouver(Dictionary<string, string[]> erros)
    {
        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }
    }
}
