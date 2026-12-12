using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Depositos;

/// <summary>
/// RF-10, RF-12, RF-13, RN-03, RN-19 e RN-20: criar, listar, editar e excluir depósitos em cofrinho (T-27, D-38, D-39). A conta de origem é
/// resolvida no Domínio (<see cref="DepositoCofrinho.CriarNoCofrinho"/>) e o bloqueio de saldo vem do
/// <see cref="SaldoGuard"/>. O depósito tira da conta e põe no cofrinho: o total do casal não muda (CA-01).
/// </summary>
public sealed class DepositoService(
    IDepositoCofrinhoRepository depositos,
    ICofrinhoRepository cofrinhos,
    IConfiguracaoRepository configuracoes,
    IEntradaRepository entradas,
    ISaidaRepository saidas,
    ITransferenciaRepository transferencias)
{
    public const string CofrinhoInexistenteMessage = "O cofrinho informado não existe.";
    public const string NaoEncontradoMessage = "O depósito informado não existe.";
    public const string CofrinhoDesativadoMessage =
        "O cofrinho está desativado e não pode receber novos depósitos.";

    /// <summary>
    /// D-38. Ordem dos erros: 400 do corpo, 404 do cofrinho inexistente, 400 do Domínio (valor e conta de origem),
    /// 422 do cofrinho desativado e por fim o <see cref="SaldoGuard"/> (422). Com erro, nada é gravado.
    /// </summary>
    public async Task<DepositoResponse> CriarAsync(int cofrinhoId, DepositoRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidarCorpo(request);

        var cofrinho = await cofrinhos.GetByIdAsync(cofrinhoId, cancellationToken)
            ?? throw new NotFoundException(CofrinhoInexistenteMessage);

        var deposito = DepositoCofrinho.CriarNoCofrinho(request.Data!.Value, request.Valor!.Value, cofrinho, request.ContaOrigem);

        if (!cofrinho.Ativo)
        {
            throw new BusinessRuleException(CofrinhoDesativadoMessage);
        }

        // RN-19 e D-14: o saldo da conta de origem até o fim do mês do depósito, já com ele, não pode ficar negativo.
        SaldoGuard.ValidarDeposito(deposito, await MovimentosAsync(cancellationToken));

        await depositos.AddAsync(deposito, cancellationToken);
        return DepositoResponse.De(deposito);
    }

    /// <summary>
    /// RF-12 e D-39: edita data, valor e conta de origem; o cofrinho não muda. Ordem dos erros: 404 do id, 400 do corpo,
    /// 400 do Domínio e por fim o <see cref="SaldoGuard"/> (422), com a versão antiga fora do cálculo. Com erro, nada muda.
    /// Cofrinho desativado não bloqueia a edição (B-04, D-39).
    /// </summary>
    public async Task<DepositoResponse> EditarAsync(int id, DepositoRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var deposito = await ObterAsync(id, cancellationToken);
        ValidarCorpo(request);

        var cofrinho = await cofrinhos.GetByIdAsync(deposito.CofrinhoId, cancellationToken)
            ?? throw new InvalidOperationException($"O cofrinho {deposito.CofrinhoId} do depósito {id} não existe.");
        var novosDados = DepositoCofrinho.CriarNoCofrinho(request.Data!.Value, request.Valor!.Value, cofrinho, request.ContaOrigem);

        // RN-19, D-14 e D-39: a versão antiga sai do cálculo, para o próprio depósito não contar duas vezes.
        SaldoGuard.ValidarDeposito(novosDados, await MovimentosAsync(cancellationToken, depositoIgnoradoId: id));

        deposito.Editar(novosDados);
        await depositos.UpdateAsync(deposito, cancellationToken);
        return DepositoResponse.De(deposito);
    }

    /// <summary>
    /// RF-12 e D-39: excluir nunca é bloqueado (sem <see cref="SaldoGuard"/>); o dinheiro volta à conta de origem e,
    /// se o cofrinho ficar negativo, isso aparece como alerta (RF-19).
    /// </summary>
    public async Task ExcluirAsync(int id, CancellationToken cancellationToken = default)
    {
        var deposito = await ObterAsync(id, cancellationToken);
        await depositos.DeleteAsync(deposito, cancellationToken);
    }

    /// <summary>D-38: filtros opcionais que valem juntos; o mês exige o ano; sem nada no filtro, lista vazia (B-08).</summary>
    public async Task<IReadOnlyList<DepositoResponse>> ListarAsync(
        int? ano,
        int? mes,
        Pessoa? pessoa,
        int? cofrinhoId,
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
        var lista = await depositos.ListAsync(de, ate, pessoa, cofrinhoId, cancellationToken);
        return lista.Select(DepositoResponse.De).ToList();
    }

    /// <summary>
    /// D-31 e D-38: movimentos que o <see cref="SaldoGuard"/> usa para a conta: os saldos iniciais da configuração
    /// (zero se ainda não informada, RN-21) e todos os movimentos gravados, de qualquer data (D-05).
    /// Na edição (D-39), <paramref name="depositoIgnoradoId"/> tira a versão antiga do depósito do cálculo.
    /// </summary>
    private async Task<MovimentosRegistrados> MovimentosAsync(CancellationToken cancellationToken, int? depositoIgnoradoId = null)
    {
        var todosOsDepositos = await depositos.ListAsync(cancellationToken);
        var configuracao = await configuracoes.GetAsync(cancellationToken);
        return new MovimentosRegistrados(
            configuracao?.SaldoInicialContaAri ?? 0m,
            configuracao?.SaldoInicialContaAsafe ?? 0m,
            await entradas.ListAsync(null, null, null, cancellationToken),
            await saidas.ListAsync(cancellationToken: cancellationToken),
            depositoIgnoradoId is { } ignorado ? todosOsDepositos.Where(d => d.Id != ignorado).ToList() : todosOsDepositos,
            await transferencias.ListAsync(cancellationToken));
    }

    private async Task<DepositoCofrinho> ObterAsync(int id, CancellationToken cancellationToken) =>
        await depositos.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(NaoEncontradoMessage);

    /// <summary>400 do corpo (D-38): data e valor obrigatórios; a conta de origem, se vier, é Ari ou Asafe.</summary>
    private static void ValidarCorpo(DepositoRequest request)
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

        if (request.ContaOrigem is not null && !Enum.IsDefined(request.ContaOrigem.Value))
        {
            erros["contaOrigem"] = ["A conta de origem deve ser Ari ou Asafe."];
        }

        LancarSeHouver(erros);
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
