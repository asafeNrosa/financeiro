using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Saidas;

/// <summary>
/// RF-06, RN-08 e RN-19: criar e listar saídas únicas (D-31). A fatura vem do <see cref="FaturaCalculator"/>,
/// o bloqueio de saldo do <see cref="SaldoGuard"/> e o responsável do <see cref="ResponsavelResolver"/>.
/// RF-07 e RF-08: criar séries recorrentes e parceladas (D-33), geradas pelo <see cref="GeradorDeSeries"/>
/// e gravadas numa única transação (<see cref="IUnitOfWork"/>).
/// </summary>
public sealed partial class SaidaService(
    ISaidaRepository saidas,
    ICategoriaRepository categorias,
    ICartaoRepository cartoes,
    ICofrinhoRepository cofrinhos,
    IConfiguracaoRepository configuracoes,
    IEntradaRepository entradas,
    IDepositoCofrinhoRepository depositos,
    ITransferenciaRepository transferencias,
    ISerieSaidaRepository series,
    IUnitOfWork unitOfWork)
{
    public const int DescricaoMaxLength = 200;

    /// <summary>D-33: limite de parcelas de uma série parcelada.</summary>
    public const int ParcelasMinimo = 2;
    public const int ParcelasMaximo = 360;
    public const string RecorrenciaMensal = "mensal";

    public const string CategoriaInexistenteMessage = "A categoria informada não existe.";
    public const string CartaoInexistenteMessage = "O cartão informado não existe.";
    public const string CofrinhoInexistenteMessage = "O cofrinho informado não existe.";
    public const string CategoriaDesativadaMessage =
        "A categoria está desativada e não pode ser usada em novos lançamentos.";
    public const string CartaoDesativadoMessage =
        "O cartão está desativado e não pode ser usado em novos lançamentos.";
    public const string CofrinhoDesativadoMessage =
        "O cofrinho está desativado e não pode ser usado em novos lançamentos.";

    /// <summary>D-31: filtros opcionais que valem juntos; o mês exige o ano; sem nada no filtro, lista vazia (B-08).</summary>
    public async Task<IReadOnlyList<SaidaResponse>> ListarAsync(
        int? ano,
        int? mes,
        Pessoa? pessoa,
        int? categoriaId,
        FormaPagamento? forma,
        int? cartaoId,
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

        if (forma is not null && !Enum.IsDefined(forma.Value))
        {
            erros["forma"] = ["A forma de pagamento não existe."];
        }

        LancarSeHouver(erros);

        var (de, ate) = Periodo(ano, mes);
        var lista = await saidas.ListAsync(de, ate, categoriaId, forma, cartaoId, cancellationToken);
        var cofrinhosPorId = (await cofrinhos.ListAsync(cancellationToken)).ToDictionary(c => c.Id);

        return lista
            .Select(s => SaidaResponse.De(s, Responsavel(s, cofrinhosPorId)))
            .Where(s => pessoa is null || s.Responsavel == pessoa)
            .ToList();
    }

    public async Task<SaidaResponse> CriarAsync(SaidaRequest request, CancellationToken cancellationToken = default)
    {
        var descricao = ValidarCorpo(request);
        var forma = request.Forma!.Value;

        // 400 das referências: id que não existe é dado inválido do corpo (D-31, D-19).
        var categoria = await categorias.GetByIdAsync(request.CategoriaId!.Value, cancellationToken);
        var cartao = forma == FormaPagamento.Credito
            ? await cartoes.GetByIdAsync(request.CartaoId!.Value, cancellationToken)
            : null;
        var cofrinho = forma == FormaPagamento.Cofrinho
            ? await cofrinhos.GetByIdAsync(request.CofrinhoId!.Value, cancellationToken)
            : null;
        ValidarReferencias(request, forma, categoria, cartao, cofrinho);

        var saida = CriarSaida(request, descricao, forma, cartao, cofrinho);

        // 422: B-05 e D-31.
        VerificarDesativadas(categoria!, cartao, cofrinho);

        // RN-19 e PA-09: o SaldoGuard decide; crédito e saída sem responsável não são bloqueados.
        SaldoGuard.ValidarSaida(saida, cofrinho, await MovimentosAsync(saida, cofrinho, cancellationToken));

        await saidas.AddAsync(saida, cancellationToken);
        return SaidaResponse.De(saida, ResponsavelResolver.Resolver(saida, cofrinho));
    }

    /// <summary>
    /// D-33 e D-34: cria a série recorrente ou parcelada e todas as saídas dela, numa única transação.
    /// Mesma ordem de erros do D-31 (400 do corpo, das referências e do Domínio, depois 422), sem o <see cref="SaldoGuard"/>
    /// (PA-09, D-14). A série é gravada primeiro, para as saídas receberem o <c>Id</c> real (nunca 0).
    /// </summary>
    public async Task<SerieSaidaResponse> CriarSerieAsync(SaidaRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.EhSerie)
        {
            throw new ArgumentException("O corpo não descreve uma série (sem recorrência e sem parcelas).", nameof(request));
        }

        var descricao = ValidarCorpo(request);
        var forma = request.Forma!.Value;

        var categoria = await categorias.GetByIdAsync(request.CategoriaId!.Value, cancellationToken);
        var cartao = forma == FormaPagamento.Credito
            ? await cartoes.GetByIdAsync(request.CartaoId!.Value, cancellationToken)
            : null;
        var cofrinho = forma == FormaPagamento.Cofrinho
            ? await cofrinhos.GetByIdAsync(request.CofrinhoId!.Value, cancellationToken)
            : null;
        ValidarReferencias(request, forma, categoria, cartao, cofrinho);

        var serie = CriarSerie(request, descricao, forma, cartao, cofrinho);

        VerificarDesativadas(categoria!, cartao, cofrinho);

        IReadOnlyList<Saida> geradas = [];
        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            await series.AddAsync(serie, token);

            // D-08 e D-33: o ano de referência da recorrente é o ano da data de início; a parcelada gera tudo (B-02).
            geradas = GeradorDeSeries.Gerar(serie, serie.DataInicio.Year, cofrinho: cofrinho)
                .Select(gerada => ComFatura(gerada, cartao))
                .ToList();
            await saidas.AddRangeAsync(geradas, token);
        }, cancellationToken);

        return SerieSaidaResponse.De(
            serie,
            geradas.Select(s => SaidaResponse.De(s, ResponsavelResolver.Resolver(s, cofrinho))).ToList());
    }

    /// <summary>D-33 e D-34: a série com os dados do corpo; na forma Cofrinho, pelo molde da saída única (RN-20).</summary>
    private static SerieSaida CriarSerie(SaidaRequest request, string descricao, FormaPagamento forma, Cartao? cartao, Cofrinho? cofrinho)
    {
        var tipo = request.Parcelas is null ? TipoSerie.Recorrente : TipoSerie.Parcelada;
        var categoriaId = request.CategoriaId!.Value;
        var valor = request.Valor!.Value;
        var diaVencimento = request.Vencimento!.Value.Day;
        var dataInicio = request.Data!.Value;

        if (forma == FormaPagamento.Cofrinho)
        {
            try
            {
                return SerieSaida.CriarPagaComCofrinho(
                    tipo, descricao, categoriaId, valor, cofrinho!, request.PessoaCofrinho,
                    diaVencimento, dataInicio, request.Recorrencia?.Fim, request.Parcelas);
            }
            catch (DomainException exception) when (exception.Campo == "pessoaCofrinhoCompartilhado")
            {
                // O campo da API é pessoaCofrinho (seção 5 do plano), como na saída única (D-31).
                throw new ValidationException("pessoaCofrinho", exception.Message);
            }
        }

        return SerieSaida.Criar(
            tipo,
            descricao,
            categoriaId,
            valor,
            forma,
            forma == FormaPagamento.Credito ? cartao!.Pessoa : request.Pessoa,
            cartao?.Id,
            diaVencimento,
            dataInicio,
            request.Recorrencia?.Fim,
            request.Parcelas);
    }

    /// <summary>
    /// RN-08, D-09 e D-10: na série no crédito, cada saída gerada recebe a fatura calculada para a data dela,
    /// com os dias do cartão no momento do lançamento. Fora do crédito, a saída fica como o gerador a criou.
    /// </summary>
    private static Saida ComFatura(Saida gerada, Cartao? cartao)
    {
        if (cartao is null)
        {
            return gerada;
        }

        var fatura = FaturaCalculator.Calcular(gerada.Data, cartao.DiaFechamento, cartao.DiaVencimento);
        return Saida.Criar(
            gerada.Data,
            gerada.CategoriaId,
            gerada.Descricao,
            gerada.Valor,
            gerada.FormaPagamento,
            pessoa: gerada.Pessoa,
            cartaoId: gerada.CartaoId,
            vencimento: gerada.Vencimento,
            faturaReferencia: fatura.FaturaReferencia,
            faturaVencimento: fatura.FaturaVencimento,
            serieId: gerada.SerieId,
            numeroParcela: gerada.NumeroParcela);
    }

    /// <summary>422 (B-05, D-31): categoria, cartão ou cofrinho desativado não entra em lançamento novo.</summary>
    private static void VerificarDesativadas(Categoria categoria, Cartao? cartao, Cofrinho? cofrinho)
    {
        if (!categoria.Ativa)
        {
            throw new BusinessRuleException(CategoriaDesativadaMessage);
        }

        if (cartao is { Ativo: false })
        {
            throw new BusinessRuleException(CartaoDesativadoMessage);
        }

        if (cofrinho is { Ativo: false })
        {
            throw new BusinessRuleException(CofrinhoDesativadoMessage);
        }
    }

    private static Saida CriarSaida(SaidaRequest request, string descricao, FormaPagamento forma, Cartao? cartao, Cofrinho? cofrinho) =>
        MontarSaida(request, descricao, forma, cartao, cofrinho, request.Data!.Value, request.Vencimento, faturaMantida: null);

    /// <summary>
    /// Monta uma saída com os dados do corpo, na <paramref name="data"/> e com o <paramref name="vencimento"/> informados
    /// (na criação, os do corpo; na edição de série, os da ocorrência, D-35). No crédito, usa a
    /// <paramref name="faturaMantida"/> ou, sem ela, calcula a fatura da data com os dias atuais do cartão (D-09).
    /// </summary>
    private static Saida MontarSaida(
        SaidaRequest request,
        string descricao,
        FormaPagamento forma,
        Cartao? cartao,
        Cofrinho? cofrinho,
        DateOnly data,
        DateOnly? vencimento,
        FaturaDaCompra? faturaMantida)
    {
        var categoriaId = request.CategoriaId!.Value;
        var valor = request.Valor!.Value;

        switch (forma)
        {
            case FormaPagamento.Cofrinho:
                try
                {
                    return Saida.CriarPagaComCofrinho(
                        data, categoriaId, descricao, valor, cofrinho!, request.PessoaCofrinho, vencimento);
                }
                catch (DomainException exception) when (exception.Campo == "pessoaCofrinhoCompartilhado")
                {
                    // O campo da API é pessoaCofrinho (seção 5 do plano).
                    throw new ValidationException("pessoaCofrinho", exception.Message);
                }

            case FormaPagamento.Credito:
                // RN-08, D-09 e D-10: a fatura é calculada com os dias do cartão no momento da compra.
                var fatura = faturaMantida ?? FaturaCalculator.Calcular(data, cartao!.DiaFechamento, cartao.DiaVencimento);
                return Saida.Criar(
                    data, categoriaId, descricao, valor, forma,
                    pessoa: cartao!.Pessoa,
                    cartaoId: cartao.Id,
                    vencimento: vencimento,
                    faturaReferencia: fatura.FaturaReferencia,
                    faturaVencimento: fatura.FaturaVencimento);

            default:
                return Saida.Criar(data, categoriaId, descricao, valor, forma, request.Pessoa, vencimento: vencimento);
        }
    }

    /// <summary>
    /// D-31: movimentos que o <see cref="SaldoGuard"/> usa. Para o cofrinho, os depósitos e as saídas dele;
    /// para a conta, os saldos iniciais da configuração (zero se ainda não informada, RN-21) e todos os movimentos.
    /// Crédito e saída sem responsável não precisam de movimentos: o guard não os bloqueia.
    /// Na edição (D-35), <paramref name="saidaIgnoradaId"/> tira a versão antiga da saída do cálculo.
    /// </summary>
    private async Task<MovimentosRegistrados> MovimentosAsync(
        Saida saida, Cofrinho? cofrinho, CancellationToken cancellationToken, int? saidaIgnoradaId = null)
    {
        IReadOnlyCollection<Saida> SemAIgnorada(IReadOnlyList<Saida> lista) =>
            saidaIgnoradaId is { } ignorada ? lista.Where(s => s.Id != ignorada).ToList() : lista;

        if (cofrinho is not null)
        {
            return new MovimentosRegistrados(
                0m,
                0m,
                [],
                SemAIgnorada(await cofrinhos.ListSaidasAsync(cofrinho.Id, cancellationToken)),
                await cofrinhos.ListDepositosAsync(cofrinho.Id, cancellationToken),
                []);
        }

        if (saida.FormaPagamento == FormaPagamento.Credito
            || ResponsavelResolver.Resolver(saida.FormaPagamento, saida.Pessoa) is null)
        {
            return new MovimentosRegistrados(0m, 0m, [], [], [], []);
        }

        var configuracao = await configuracoes.GetAsync(cancellationToken);
        return new MovimentosRegistrados(
            configuracao?.SaldoInicialContaAri ?? 0m,
            configuracao?.SaldoInicialContaAsafe ?? 0m,
            await entradas.ListAsync(null, null, null, cancellationToken),
            SemAIgnorada(await saidas.ListAsync(cancellationToken: cancellationToken)),
            await depositos.ListAsync(cancellationToken),
            await transferencias.ListAsync(cancellationToken));
    }

    /// <summary>400 do corpo (D-31): obrigatórios, enums, descrição e os campos que valem para cada forma.</summary>
    private static string ValidarCorpo(SaidaRequest request)
    {
        var erros = new Dictionary<string, string[]>();
        void Erro(string campo, string mensagem) => erros.TryAdd(campo, [mensagem]);

        if (request.Data is null)
        {
            Erro("data", "Informe a data.");
        }

        if (request.CategoriaId is null)
        {
            Erro("categoriaId", "Informe a categoria.");
        }

        var descricao = request.Descricao?.Trim();
        if (string.IsNullOrEmpty(descricao))
        {
            Erro("descricao", "A descrição é obrigatória.");
        }
        else if (descricao.Length > DescricaoMaxLength)
        {
            Erro("descricao", $"A descrição deve ter no máximo {DescricaoMaxLength} caracteres.");
        }

        if (request.Valor is null)
        {
            Erro("valor", "Informe o valor.");
        }

        if (request.Pessoa is not null && !Enum.IsDefined(request.Pessoa.Value))
        {
            Erro("pessoa", "A pessoa deve ser Ari ou Asafe.");
        }

        if (request.PessoaCofrinho is not null && !Enum.IsDefined(request.PessoaCofrinho.Value))
        {
            Erro("pessoaCofrinho", "A pessoa deve ser Ari ou Asafe.");
        }

        if (request.Forma is null)
        {
            Erro("forma", "Informe a forma de pagamento.");
        }
        else if (!Enum.IsDefined(request.Forma.Value))
        {
            Erro("forma", "A forma de pagamento não existe.");
        }
        else
        {
            ValidarCamposDaForma(request, request.Forma.Value, Erro);
        }

        if (request.EhSerie)
        {
            ValidarCamposDaSerie(request, Erro);
        }

        LancarSeHouver(erros);
        return descricao!;
    }

    /// <summary>400 da série (D-33): recorrência ou parcelas e vencimento obrigatório (RF-08, PA-05). A forma Cofrinho segue o D-34.</summary>
    private static void ValidarCamposDaSerie(SaidaRequest request, Action<string, string> erro)
    {
        if (request.Vencimento is null)
        {
            erro("vencimento", "Conta fixa (recorrente ou parcelada) exige a data de vencimento.");
        }

        if (request.Recorrencia is not null && request.Parcelas is not null)
        {
            erro("recorrencia", "Informe a recorrência ou as parcelas, não as duas.");
            return;
        }

        if (request.Parcelas is { } parcelas)
        {
            if (parcelas is < ParcelasMinimo or > ParcelasMaximo)
            {
                erro("parcelas", $"O número de parcelas deve estar entre {ParcelasMinimo} e {ParcelasMaximo}.");
            }
            else if (request.Data is { } inicio && MesIndex(inicio) + parcelas - 1 > MesIndex(DateOnly.MaxValue))
            {
                erro("parcelas", "A última parcela passaria de dezembro de 9999.");
            }
        }

        if (request.Recorrencia is { } recorrencia)
        {
            if (string.IsNullOrWhiteSpace(recorrencia.Tipo))
            {
                erro("recorrencia.tipo", $"Informe o tipo da recorrência ({RecorrenciaMensal}).");
            }
            else if (!string.Equals(recorrencia.Tipo.Trim(), RecorrenciaMensal, StringComparison.OrdinalIgnoreCase))
            {
                erro("recorrencia.tipo", $"O único tipo de recorrência aceito é {RecorrenciaMensal}.");
            }

            if (recorrencia.Fim is { } fim && request.Data is { } inicio && MesIndex(fim) < MesIndex(inicio))
            {
                erro("recorrencia.fim", "A data final não pode ser de um mês anterior ao da data inicial.");
            }
        }
    }

    /// <summary>Posição do mês na linha do tempo, para comparar meses sem olhar o dia.</summary>
    private static int MesIndex(DateOnly data) => data.Year * 12 + data.Month - 1;

    private static void ValidarCamposDaForma(SaidaRequest request, FormaPagamento forma, Action<string, string> erro)
    {
        var precisaDePessoa = forma is FormaPagamento.Pix or FormaPagamento.Debito or FormaPagamento.Vr or FormaPagamento.Vt;
        if (precisaDePessoa && request.Pessoa is null)
        {
            erro("pessoa", "Informe a pessoa que paga a saída.");
        }

        if (forma is FormaPagamento.ADefinir or FormaPagamento.BoletoDebitoAuto or FormaPagamento.Dinheiro or FormaPagamento.Cofrinho
            && request.Pessoa is not null)
        {
            erro("pessoa", forma == FormaPagamento.Cofrinho
                ? "Na saída paga com cofrinho, a pessoa vem do titular do cofrinho ou de pessoaCofrinho."
                : "Esta forma de pagamento não tem responsável; não informe a pessoa.");
        }

        if (forma == FormaPagamento.Credito)
        {
            if (request.CartaoId is null)
            {
                erro("cartaoId", "Informe o cartão da compra no crédito.");
            }
        }
        else if (request.CartaoId is not null)
        {
            erro("cartaoId", "O cartão só é informado quando a forma é Crédito.");
        }

        if (forma == FormaPagamento.Cofrinho)
        {
            if (request.CofrinhoId is null)
            {
                erro("cofrinhoId", "Informe o cofrinho usado para pagar a saída.");
            }
        }
        else
        {
            if (request.CofrinhoId is not null)
            {
                erro("cofrinhoId", "O cofrinho só é informado quando a forma é Cofrinho.");
            }

            if (request.PessoaCofrinho is not null)
            {
                erro("pessoaCofrinho", "A pessoa do cofrinho só é informada quando a forma é Cofrinho.");
            }
        }
    }

    /// <summary>400 das referências (D-31): inexistente, pessoa diferente da dona do cartão e pessoa em cofrinho não compartilhado.</summary>
    private static void ValidarReferencias(
        SaidaRequest request, FormaPagamento forma, Categoria? categoria, Cartao? cartao, Cofrinho? cofrinho)
    {
        var erros = new Dictionary<string, string[]>();
        if (categoria is null)
        {
            erros["categoriaId"] = [CategoriaInexistenteMessage];
        }

        if (forma == FormaPagamento.Credito)
        {
            if (cartao is null)
            {
                erros["cartaoId"] = [CartaoInexistenteMessage];
            }
            else if (request.Pessoa is not null && request.Pessoa != cartao.Pessoa)
            {
                erros["pessoa"] = [$"O cartão informado é de {cartao.Pessoa}."];
            }
        }

        if (forma == FormaPagamento.Cofrinho)
        {
            if (cofrinho is null)
            {
                erros["cofrinhoId"] = [CofrinhoInexistenteMessage];
            }
            else if (cofrinho.Titular != TitularCofrinho.Compartilhado && request.PessoaCofrinho is not null)
            {
                erros["pessoaCofrinho"] = ["A pessoa do cofrinho só é informada em cofrinho Compartilhado."];
            }
        }

        LancarSeHouver(erros);
    }

    private static Pessoa? Responsavel(Saida saida, IReadOnlyDictionary<int, Cofrinho> cofrinhosPorId) =>
        saida.FormaPagamento == FormaPagamento.Cofrinho && saida.CofrinhoId is { } cofrinhoId
            ? ResponsavelResolver.Resolver(saida, cofrinhosPorId[cofrinhoId])
            : ResponsavelResolver.Resolver(saida, null);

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
