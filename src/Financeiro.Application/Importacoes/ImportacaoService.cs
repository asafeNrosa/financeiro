using System.Globalization;
using Financeiro.Application.Configuracoes;
using Financeiro.Application.Errors;
using Financeiro.Application.Paineis;
using Financeiro.Application.Repositories;
using Financeiro.Application.Saidas;
using Financeiro.Domain;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Financeiro.Domain.Errors;
using Financeiro.Domain.Services;

namespace Financeiro.Application.Importacoes;

/// <summary>
/// RF-21, B-09 e D-49 a D-51: importa a planilha (saldos iniciais, cofrinhos, entradas, saídas e aportes) numa única
/// transação e devolve o relatório. Linha problemática é ignorada com o motivo, e as outras entram. O
/// <see cref="SaldoGuard"/> não é chamado: é histórico, e saldo negativo aparece como alerta (RF-19).
/// </summary>
public sealed class ImportacaoService(
    IPlanilhaReader reader,
    ConfiguracaoService configuracaoService,
    IConfiguracaoRepository configuracoes,
    ICategoriaRepository categorias,
    ICofrinhoRepository cofrinhos,
    ICartaoRepository cartoes,
    IEntradaRepository entradas,
    ISaidaRepository saidas,
    IDepositoCofrinhoRepository depositos,
    IUnitOfWork unitOfWork,
    IClock clock)
{
    /// <summary>D-49: limite do arquivo, 5 MB.</summary>
    public const long TamanhoMaximoDoArquivo = 5 * 1024 * 1024;

    /// <summary>Maior valor que a coluna <c>decimal(18,2)</c> guarda (C-10).</summary>
    private const decimal ValorMaximo = 9_999_999_999_999_999.99m;

    private const string ValorInvalidoPrefixo = "Valor inválido: ";
    private const string MetaInvalidaPrefixo = "Valor inválido na meta: ";

    public const string ArquivoObrigatorioMessage = "Envie a planilha .xlsx no campo arquivo.";
    public const string ArquivoGrandeMessage = "O arquivo deve ter no máximo 5 MB.";
    public const string JaImportadaMessage =
        "Há lançamentos desta planilha já importados, ou outra importação em andamento. Nada foi gravado.";
    public const string SemTransferenciasAviso =
        "A planilha não traz transferências entre as contas: nenhuma foi importada.";
    public const string DataAviso =
        "A planilha só informa o mês: todos os lançamentos foram gravados no dia 1.";

    public const string DescricaoVaziaMotivo = "Descrição vazia.";
    public const string CelulaComFormulaMotivo = "Célula com fórmula: só valores digitados são importados.";
    public const string ResgateMotivo = "Resgate não suportado.";
    public const string CompartilhadoSemPessoaMotivo =
        "Cofrinho compartilhado sem pessoa: a planilha não diz de quem é a movimentação.";
    public const string OutrosSemPessoaMotivo = "Entrada de OUTROS sem uma forma que indique a pessoa.";

    public async Task<ImportacaoResponse> ImportarAsync(ImportacaoRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Validar(request);
        var ano = request.Ano!.Value;
        var planilha = reader.Ler(request.Arquivo!);

        // D-49: não há como desfazer a importação; o limite evita que um ano digitado errado grave tudo no ano errado.
        var anoMaximo = clock.Hoje().Year + 1;
        if (ano > anoMaximo)
        {
            throw new BusinessRuleException($"Só é possível importar até o ano seguinte ao atual ({anoMaximo}).");
        }

        IReadOnlyList<RelatorioDaAba> abas = [];
        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async token => abas = await ImportarAbasAsync(ano, planilha, token), cancellationToken);
        }
        catch (Exception exception) when (exception is UniqueConstraintException or ConcurrentWriteException)
        {
            // B-10: o índice único de OrigemImportacao não deixa duplicar; ignorar só as repetidas é a T-38.
            throw new BusinessRuleException(JaImportadaMessage);
        }

        var relatorio = abas.Select(a => a.ParaResponse()).ToList();
        return new ImportacaoResponse(
            ano,
            relatorio.Sum(a => a.Importadas.Count),
            relatorio.Sum(a => a.Ignoradas.Count),
            relatorio,
            [DataAviso, SemTransferenciasAviso]);
    }

    private static void Validar(ImportacaoRequest request)
    {
        var erros = new Dictionary<string, string[]>();
        if (request.Ano is null)
        {
            erros["ano"] = ["Informe o ano da planilha."];
        }
        else if (request.Ano is < PainelService.AnoMinimo or > PainelService.AnoMaximo)
        {
            erros["ano"] = [$"O ano deve estar entre {PainelService.AnoMinimo} e {PainelService.AnoMaximo}."];
        }

        if (request.Arquivo is null || request.TamanhoDoArquivo == 0)
        {
            erros["arquivo"] = [ArquivoObrigatorioMessage];
        }
        else if (request.TamanhoDoArquivo > TamanhoMaximoDoArquivo)
        {
            erros["arquivo"] = [ArquivoGrandeMessage];
        }

        if (erros.Count > 0)
        {
            throw new ValidationException(erros);
        }
    }

    /// <summary>A ordem importa: as entradas, as saídas e os aportes usam os cofrinhos da planilha.</summary>
    private async Task<IReadOnlyList<RelatorioDaAba>> ImportarAbasAsync(
        int ano, PlanilhaLida planilha, CancellationToken cancellationToken)
    {
        var dashboard = new RelatorioDaAba("DASHBOARD");
        var abaCofrinhos = new RelatorioDaAba("COFRINHOS");
        var abaEntradas = new RelatorioDaAba("ENTRADAS");
        var abaSaidas = new RelatorioDaAba("SAÍDAS");
        var chaves = new ChavesDeOrigem(ano);

        var ehAnoInicial = await ImportarSaldosDasContasAsync(ano, planilha, dashboard, cancellationToken);
        var cofrinhosPorNome = await ImportarCofrinhosAsync(planilha.Cofrinhos, ehAnoInicial, abaCofrinhos, cancellationToken);
        await ImportarEntradasAsync(ano, planilha.Entradas, cofrinhosPorNome, chaves, abaEntradas, cancellationToken);
        await ImportarSaidasAsync(ano, planilha.Saidas, cofrinhosPorNome, chaves, abaSaidas, cancellationToken);
        await ImportarMovimentosDeCofrinhoAsync(
            ano, planilha.MovimentosDeCofrinho, cofrinhosPorNome, chaves, abaSaidas, cancellationToken);

        return [dashboard, abaCofrinhos, abaEntradas, abaSaidas];
    }

    /// <summary>
    /// RF-04, RN-21 e D-51: saldos iniciais das contas. Célula sem valor não apaga o que está gravado. Devolve
    /// <c>false</c> quando a configuração é de outro ano inicial: os saldos da planilha não valem.
    /// </summary>
    private async Task<bool> ImportarSaldosDasContasAsync(
        int ano, PlanilhaLida planilha, RelatorioDaAba relatorio, CancellationToken cancellationToken)
    {
        var atual = await configuracoes.GetAsync(cancellationToken);
        var ehAnoInicial = atual is null || atual.AnoInicial == ano;
        var lidos = new Dictionary<Pessoa, decimal>();

        foreach (var (pessoa, celula, linha) in new[]
        {
            (Pessoa.Ari, planilha.SaldoInicialAri, 5),
            (Pessoa.Asafe, planilha.SaldoInicialAsafe, 6),
        })
        {
            if (celula.SemValor)
            {
                continue;
            }

            await ImportarCelulaAsync(relatorio, linha, celula, null, $"Saldo inicial da conta de {pessoa}", () =>
            {
                if (!ehAnoInicial)
                {
                    throw new LinhaIgnoradaException(
                        $"O saldo inicial só vale para o ano inicial ({atual!.AnoInicial}); nos outros anos ele é calculado.");
                }

                // A entidade confere o valor (D-26, D-29).
                var valor = ValorDe(celula);
                _ = Configuracao.Criar(ano, valor, 0m);
                lidos[pessoa] = valor;
                return Task.CompletedTask;
            });
        }

        if (lidos.Count > 0)
        {
            var gravados = new Dictionary<Pessoa, decimal>
            {
                [Pessoa.Ari] = atual?.SaldoInicialContaAri ?? 0m,
                [Pessoa.Asafe] = atual?.SaldoInicialContaAsafe ?? 0m,
            };
            foreach (var (pessoa, valor) in lidos)
            {
                AvisarTrocaDeSaldo(relatorio, $"da conta de {pessoa}", gravados[pessoa], valor);
                gravados[pessoa] = valor;
            }

            await configuracaoService.InformarAsync(
                new ConfiguracaoRequest(ano, gravados[Pessoa.Ari], gravados[Pessoa.Asafe]), cancellationToken);
        }

        return ehAnoInicial;
    }

    /// <summary>
    /// RF-03, D-50 e D-51: cria os cofrinhos que faltam e completa os que existem. Devolve todos os do banco, por nome.
    /// </summary>
    private async Task<Dictionary<string, Cofrinho>> ImportarCofrinhosAsync(
        IReadOnlyList<LinhaDeCofrinho> linhas, bool ehAnoInicial, RelatorioDaAba relatorio, CancellationToken cancellationToken)
    {
        // TryAdd: o comparador pode igualar nomes que a collation do banco distingue.
        var porNome = new Dictionary<string, Cofrinho>(TextosDaPlanilha.Comparador);
        foreach (var cofrinho in await cofrinhos.ListAsync(cancellationToken))
        {
            porNome.TryAdd(cofrinho.Nome, cofrinho);
        }

        var jaLidos = new HashSet<string>(TextosDaPlanilha.Comparador);
        foreach (var linha in linhas)
        {
            if (linha.Nome is null && linha.SaldoInicial.SemValor && linha.Meta.SemValor)
            {
                continue;
            }

            await ImportarCelulaAsync(relatorio, linha.Linha, linha.SaldoInicial, null, linha.Nome, async () =>
            {
                var titular = linha.Titular is not null && TextosDaPlanilha.Titulares.TryGetValue(linha.Titular, out var lido)
                    ? lido
                    : throw new LinhaIgnoradaException($"Titular desconhecido: \"{linha.Titular}\".");
                var saldoInicial = linha.SaldoInicial.SemValor ? 0m : ValorDe(linha.SaldoInicial);
                var meta = linha.Meta.SemValor ? 0m : ValorDe(linha.Meta, MetaInvalidaPrefixo);

                // A entidade confere os dados (D-27, D-29), também quando o cofrinho já existe.
                var daPlanilha = Cofrinho.Criar(linha.Nome, titular, linha.Objetivo, saldoInicial, meta);
                if (!jaLidos.Add(daPlanilha.Nome))
                {
                    throw new LinhaIgnoradaException("Cofrinho repetido na aba.");
                }

                if (porNome.TryGetValue(daPlanilha.Nome, out var existente))
                {
                    porNome[daPlanilha.Nome] =
                        await CompletarCofrinhoAsync(existente.Id, daPlanilha, ehAnoInicial, relatorio, cancellationToken);
                    return;
                }

                // A comparação final é a do banco: uma colisão no índice derrubaria a transação inteira.
                if (await cofrinhos.NameExistsAsync(daPlanilha.Nome, null, cancellationToken))
                {
                    throw new LinhaIgnoradaException("Já existe um cofrinho com um nome equivalente.");
                }

                await cofrinhos.AddAsync(daPlanilha, cancellationToken);
                porNome.Add(daPlanilha.Nome, daPlanilha);
                relatorio.Avisar($"Cofrinho criado: \"{daPlanilha.Nome}\" ({daPlanilha.Titular}).");
            });
        }

        return porNome;
    }

    /// <summary>D-51: aplica o saldo inicial e preenche objetivo e meta vazios; nome e titular não mudam.</summary>
    private async Task<Cofrinho> CompletarCofrinhoAsync(
        int id, Cofrinho daPlanilha, bool ehAnoInicial, RelatorioDaAba relatorio, CancellationToken cancellationToken)
    {
        var cofrinho = (await cofrinhos.GetByIdAsync(id, cancellationToken))!;

        if (daPlanilha.SaldoInicial > 0m)
        {
            if (ehAnoInicial)
            {
                AvisarTrocaDeSaldo(relatorio, $"do cofrinho \"{cofrinho.Nome}\"", cofrinho.SaldoInicial, daPlanilha.SaldoInicial);
                cofrinho.InformarSaldoInicial(daPlanilha.SaldoInicial);
            }
            else
            {
                relatorio.Avisar($"Saldo inicial do cofrinho \"{cofrinho.Nome}\" não aplicado: a planilha não é do ano inicial.");
            }
        }

        if (daPlanilha.Titular != cofrinho.Titular)
        {
            relatorio.Avisar(
                $"O cofrinho \"{cofrinho.Nome}\" é de {daPlanilha.Titular} na planilha e de {cofrinho.Titular} no sistema: " +
                "vale o do sistema.");
        }

        cofrinho.Editar(
            cofrinho.Nome,
            cofrinho.Titular,
            cofrinho.Objetivo ?? daPlanilha.Objetivo,
            cofrinho.Meta == 0m ? daPlanilha.Meta : cofrinho.Meta);
        await cofrinhos.UpdateAsync(cofrinho, cancellationToken);
        return cofrinho;
    }

    /// <summary>RF-09, RN-14 e D-51: entradas. Se a conta é um cofrinho, grava também o depósito nele.</summary>
    private async Task ImportarEntradasAsync(
        int ano,
        IReadOnlyList<LinhaMensal> linhas,
        Dictionary<string, Cofrinho> cofrinhosPorNome,
        ChavesDeOrigem chaves,
        RelatorioDaAba relatorio,
        CancellationToken cancellationToken)
    {
        await ImportarMesesAsync(linhas, relatorio, async (linha, mes) =>
        {
            var descricao = linha.Descricao ?? throw new LinhaIgnoradaException(DescricaoVaziaMotivo);
            var valor = ValorDe(mes.Valor);
            var pessoaDoBloco = PessoaDoBloco(linha.Grupo);
            var (forma, cofrinho) = mes.Forma is null ? (null, null) : ResolverForma(mes.Forma, cofrinhosPorNome);
            var data = DataDe(ano, mes.Mes);

            DepositoCofrinho CriarDeposito(string? chave) =>
                DepositoCofrinho.CriarNoCofrinho(data, valor, cofrinho!, pessoaDoBloco, chave);

            Pessoa pessoa;
            if (cofrinho is not null)
            {
                if (cofrinho.Titular == TitularCofrinho.Compartilhado && pessoaDoBloco is null)
                {
                    throw new LinhaIgnoradaException(CompartilhadoSemPessoaMotivo);
                }

                // D-38: a entidade resolve o titular e recusa o cofrinho da outra pessoa.
                pessoa = CriarDeposito(null).ContaOrigem;
            }
            else
            {
                if (pessoaDoBloco is not null && forma?.Pessoa is not null && forma.Pessoa != pessoaDoBloco)
                {
                    throw new LinhaIgnoradaException(
                        $"Pessoa e conta divergentes: a linha é de {pessoaDoBloco} e a conta é \"{mes.Forma}\".");
                }

                pessoa = pessoaDoBloco ?? forma?.Pessoa ?? throw new LinhaIgnoradaException(OutrosSemPessoaMotivo);
            }

            Entrada CriarEntrada(string? chave) => Entrada.Criar(
                data, TextosDaPlanilha.TipoDaEntrada(descricao, forma?.Forma), valor, pessoa, descricao, chave);

            // Confere os dados antes de gerar a chave, que conta as repetições só do que entra.
            _ = CriarEntrada(null);
            var chave = chaves.Gerar("entradas", mes.Mes, linha.Grupo, descricao, valor, mes.Forma);
            await entradas.AddAsync(CriarEntrada(chave), cancellationToken);
            if (cofrinho is not null)
            {
                await depositos.AddAsync(CriarDeposito(chave), cancellationToken);
                relatorio.Avisar(
                    $"{mes.Valor.Endereco}: entrada recebida no cofrinho \"{cofrinho.Nome}\", gravada como entrada na conta " +
                    $"de {pessoa} e depósito no cofrinho.");
            }
        });
    }

    /// <summary>RF-06, D-50 e D-51: saídas individuais, sem série. Forma vazia é "A definir" (B-12).</summary>
    private async Task ImportarSaidasAsync(
        int ano,
        IReadOnlyList<LinhaMensal> linhas,
        Dictionary<string, Cofrinho> cofrinhosPorNome,
        ChavesDeOrigem chaves,
        RelatorioDaAba relatorio,
        CancellationToken cancellationToken)
    {
        var categoriasPorNome = new Dictionary<string, Categoria>(TextosDaPlanilha.Comparador);
        foreach (var categoria in await categorias.ListAsync(somenteAtivas: false, cancellationToken))
        {
            categoriasPorNome.TryAdd(categoria.Nome, categoria);
        }

        var cartoesPorPessoa = new Dictionary<Pessoa, Cartao>();
        var paraExtras = new Dictionary<string, int>(TextosDaPlanilha.Comparador);
        var novas = new List<Saida>();

        await ImportarMesesAsync(linhas, relatorio, async (linha, mes) =>
        {
            var descricao = linha.Descricao ?? throw new LinhaIgnoradaException(DescricaoVaziaMotivo);
            if (descricao.Length > SaidaService.DescricaoMaxLength)
            {
                throw new LinhaIgnoradaException(
                    $"A descrição deve ter no máximo {SaidaService.DescricaoMaxLength} caracteres.");
            }

            var valor = ValorDe(mes.Valor);
            var data = DataDe(ano, mes.Mes);

            // Confere o valor antes de criar categoria ou cartão, para uma linha inválida não deixar cadastro sem uso.
            _ = Saida.Criar(data, 0, descricao, valor, FormaPagamento.ADefinir);

            var (forma, cofrinho) = mes.Forma is null
                ? (new FormaDaPlanilha(FormaPagamento.ADefinir, null), null)
                : ResolverForma(mes.Forma, cofrinhosPorNome);
            if (cofrinho is { Titular: TitularCofrinho.Compartilhado })
            {
                throw new LinhaIgnoradaException(CompartilhadoSemPessoaMotivo);
            }

            var categoria = await ObterCategoriaAsync(linha.Grupo, categoriasPorNome, relatorio, cancellationToken);
            var cartao = forma?.Forma == FormaPagamento.Credito
                ? await ObterCartaoAsync(forma.Pessoa!.Value, cartoesPorPessoa, relatorio, cancellationToken)
                : null;
            var chave = chaves.Gerar("saidas", mes.Mes, linha.Grupo, descricao, valor, mes.Forma);

            novas.Add(CriarSaida(data, categoria.Id, descricao, valor, forma, cartao, cofrinho, chave));
            if (TextosDaPlanilha.BlocosDeCartao.Contains(linha.Grupo!))
            {
                paraExtras[linha.Grupo!] = paraExtras.GetValueOrDefault(linha.Grupo!) + 1;
            }
        });

        await saidas.AddRangeAsync(novas, cancellationToken);
        foreach (var (bloco, quantidade) in paraExtras)
        {
            relatorio.Avisar(
                $"{quantidade} lançamento(s) do bloco {bloco} foram para a categoria {TextosDaPlanilha.CategoriaExtras}.");
        }
    }

    private static Saida CriarSaida(
        DateOnly data,
        int categoriaId,
        string descricao,
        decimal valor,
        FormaDaPlanilha? forma,
        Cartao? cartao,
        Cofrinho? cofrinho,
        string chave)
    {
        if (cofrinho is not null)
        {
            return Saida.CriarPagaComCofrinho(data, categoriaId, descricao, valor, cofrinho, origemImportacao: chave);
        }

        if (cartao is not null)
        {
            // RN-08, D-09 e D-10: sem dias no cartão, a fatura vence na data da compra.
            var fatura = FaturaCalculator.Calcular(data, cartao.DiaFechamento, cartao.DiaVencimento);
            return Saida.Criar(
                data, categoriaId, descricao, valor, FormaPagamento.Credito,
                pessoa: cartao.Pessoa,
                cartaoId: cartao.Id,
                faturaReferencia: fatura.FaturaReferencia,
                faturaVencimento: fatura.FaturaVencimento,
                origemImportacao: chave);
        }

        return Saida.Criar(data, categoriaId, descricao, valor, forma!.Forma, forma.Pessoa, origemImportacao: chave);
    }

    /// <summary>RF-10 e D-50: aporte vira depósito, da conta do titular do cofrinho; resgate não é suportado.</summary>
    private async Task ImportarMovimentosDeCofrinhoAsync(
        int ano,
        IReadOnlyList<LinhaMensal> linhas,
        Dictionary<string, Cofrinho> cofrinhosPorNome,
        ChavesDeOrigem chaves,
        RelatorioDaAba relatorio,
        CancellationToken cancellationToken)
    {
        await ImportarMesesAsync(linhas, relatorio, async (linha, mes) =>
        {
            if (!TextosDaPlanilha.Comparador.Equals(linha.Grupo, TextosDaPlanilha.MovimentoDeCofrinho))
            {
                throw new LinhaIgnoradaException($"Bloco desconhecido na movimentação de cofrinhos: \"{linha.Grupo}\".");
            }

            if (TextosDaPlanilha.Comparador.Equals(linha.Descricao, TextosDaPlanilha.Resgate))
            {
                throw new LinhaIgnoradaException(ResgateMotivo);
            }

            if (!TextosDaPlanilha.Comparador.Equals(linha.Descricao, TextosDaPlanilha.Aporte))
            {
                throw new LinhaIgnoradaException($"Tipo de movimentação desconhecido: \"{linha.Descricao}\".");
            }

            var valor = ValorDe(mes.Valor);
            var nome = mes.Forma ?? throw new LinhaIgnoradaException("Cofrinho não informado.");
            var cofrinho = ObterCofrinhoAtivo(nome, cofrinhosPorNome) ?? throw CofrinhoInexistente(nome);
            if (cofrinho.Titular == TitularCofrinho.Compartilhado)
            {
                throw new LinhaIgnoradaException(CompartilhadoSemPessoaMotivo);
            }

            DepositoCofrinho Criar(string? chave) =>
                DepositoCofrinho.CriarNoCofrinho(DataDe(ano, mes.Mes), valor, cofrinho, null, chave);

            _ = Criar(null);
            var chave = chaves.Gerar("saidas", mes.Mes, linha.Grupo, linha.Descricao, valor, mes.Forma);
            await depositos.AddAsync(Criar(chave), cancellationToken);
        });
    }

    /// <summary>Passa por todas as células de valor das linhas; as vazias ou com zero não entram no relatório (D-50).</summary>
    private static async Task ImportarMesesAsync(
        IReadOnlyList<LinhaMensal> linhas, RelatorioDaAba relatorio, Func<LinhaMensal, CelulaDoMes, Task> importar)
    {
        foreach (var linha in linhas)
        {
            foreach (var mes in linha.Meses.Where(m => !m.Valor.SemValor))
            {
                await ImportarCelulaAsync(
                    relatorio, linha.Linha, mes.Valor, mes.Mes, linha.Descricao, () => importar(linha, mes));
            }
        }
    }

    /// <summary>B-09: o que não pode ser importado vira uma linha ignorada, com o motivo, e a importação segue.</summary>
    private static async Task ImportarCelulaAsync(
        RelatorioDaAba relatorio, int linha, CelulaDeValor celula, int? mes, string? descricao, Func<Task> importar)
    {
        try
        {
            await importar();
            relatorio.Importada(linha, celula, mes, descricao);
        }
        catch (LinhaIgnoradaException exception)
        {
            relatorio.Ignorada(linha, celula, mes, descricao, exception.Message);
        }
        catch (DomainException exception)
        {
            var prefixo = exception.Campo switch
            {
                "meta" => MetaInvalidaPrefixo,
                "valor" => ValorInvalidoPrefixo,
                var campo when campo.StartsWith("saldoInicial", StringComparison.Ordinal) => ValorInvalidoPrefixo,
                _ => string.Empty,
            };
            relatorio.Ignorada(linha, celula, mes, descricao, prefixo + exception.Message);
        }
    }

    /// <summary>O número da célula. O sinal e as casas decimais são conferidos pelas entidades (B-03, D-29).</summary>
    private static decimal ValorDe(CelulaDeValor celula, string prefixo = ValorInvalidoPrefixo) => celula.Tipo switch
    {
        TipoDeCelula.Formula => throw new LinhaIgnoradaException(CelulaComFormulaMotivo),
        TipoDeCelula.Numero when celula.Numero <= ValorMaximo => celula.Numero,
        TipoDeCelula.Numero => throw new LinhaIgnoradaException($"{prefixo}maior que o máximo aceito."),
        _ => throw new LinhaIgnoradaException($"{prefixo}\"{celula.Texto}\" não é um número."),
    };

    /// <summary>D-51: a planilha só tem o mês; o lançamento fica no dia 1.</summary>
    private static DateOnly DataDe(int ano, int mes) => new(ano, mes, 1);

    private static Pessoa? PessoaDoBloco(string? grupo)
    {
        if (grupo is not null && TextosDaPlanilha.Pessoas.TryGetValue(grupo, out var pessoa))
        {
            return pessoa;
        }

        return TextosDaPlanilha.Comparador.Equals(grupo, TextosDaPlanilha.BlocoOutros)
            ? null
            : throw new LinhaIgnoradaException($"Pessoa desconhecida: \"{grupo}\".");
    }

    /// <summary>D-50: a forma da planilha é uma forma do sistema ou o nome de um cofrinho (só um dos dois vem preenchido).</summary>
    private static (FormaDaPlanilha? Forma, Cofrinho? Cofrinho) ResolverForma(
        string texto, Dictionary<string, Cofrinho> cofrinhosPorNome)
    {
        if (TextosDaPlanilha.Formas.TryGetValue(texto, out var forma))
        {
            return (forma, null);
        }

        if (ObterCofrinhoAtivo(texto, cofrinhosPorNome) is { } cofrinho)
        {
            return (null, cofrinho);
        }

        throw texto.Contains("cofrinho", StringComparison.OrdinalIgnoreCase)
            ? CofrinhoInexistente(texto)
            : new LinhaIgnoradaException($"Forma desconhecida: \"{texto}\".");
    }

    private static Cofrinho? ObterCofrinhoAtivo(string nome, Dictionary<string, Cofrinho> cofrinhosPorNome)
    {
        var cofrinho = cofrinhosPorNome.GetValueOrDefault(nome);
        return cofrinho is { Ativo: false }
            ? throw new LinhaIgnoradaException(SaidaService.CofrinhoDesativadoMessage)
            : cofrinho;
    }

    private static LinhaIgnoradaException CofrinhoInexistente(string nome) => new($"Cofrinho inexistente: \"{nome}\".");

    /// <summary>D-50: categoria do bloco, com o alias, os blocos de cartão (Extras) e as que a importação cria.</summary>
    private async Task<Categoria> ObterCategoriaAsync(
        string? bloco, Dictionary<string, Categoria> porNome, RelatorioDaAba relatorio, CancellationToken cancellationToken)
    {
        if (bloco is null)
        {
            throw new LinhaIgnoradaException("Categoria vazia.");
        }

        var nome = TextosDaPlanilha.BlocosDeCartao.Contains(bloco)
            ? TextosDaPlanilha.CategoriaExtras
            : TextosDaPlanilha.AliasDeCategoria.GetValueOrDefault(bloco, bloco);

        if (porNome.TryGetValue(nome, out var categoria))
        {
            return categoria.Ativa ? categoria : throw new LinhaIgnoradaException(SaidaService.CategoriaDesativadaMessage);
        }

        if (!TextosDaPlanilha.CategoriasACriar.TryGetValue(nome, out var nomeNovo))
        {
            throw new LinhaIgnoradaException($"Categoria desconhecida: \"{bloco}\".");
        }

        categoria = Categoria.Criar(nomeNovo);
        await categorias.AddAsync(categoria, cancellationToken);
        porNome.Add(categoria.Nome, categoria);
        relatorio.Avisar($"Categoria criada: \"{categoria.Nome}\".");
        return categoria;
    }

    /// <summary>D-50: o cartão genérico "Crédito Ari" ou "Crédito Asafe", criado sem dias se não existir (D-10, C-17).</summary>
    private async Task<Cartao> ObterCartaoAsync(
        Pessoa pessoa, Dictionary<Pessoa, Cartao> porPessoa, RelatorioDaAba relatorio, CancellationToken cancellationToken)
    {
        if (!porPessoa.TryGetValue(pessoa, out var cartao))
        {
            var nome = TextosDaPlanilha.NomeDoCartao(pessoa);
            cartao = (await cartoes.ListAsync(cancellationToken))
                .FirstOrDefault(c => c.Pessoa == pessoa && TextosDaPlanilha.Comparador.Equals(c.Nome, nome));
            if (cartao is null)
            {
                cartao = Cartao.Criar(nome, pessoa, null, null);
                await cartoes.AddAsync(cartao, cancellationToken);
                relatorio.Avisar($"Cartão criado: \"{nome}\", sem dias de fechamento e vencimento.");
            }
            else if (cartao.DiaFechamento is not null)
            {
                relatorio.Avisar(
                    $"O cartão \"{nome}\" tem dias cadastrados: a fatura segue esses dias, e os saldos por mês podem diferir da planilha.");
            }

            porPessoa.Add(pessoa, cartao);
        }

        return cartao.Ativo ? cartao : throw new LinhaIgnoradaException(SaidaService.CartaoDesativadoMessage);
    }

    /// <summary>D-51: trocar um saldo inicial já informado é avisado; preencher o que estava zerado, não.</summary>
    private static void AvisarTrocaDeSaldo(RelatorioDaAba relatorio, string de, decimal atual, decimal novo)
    {
        if (atual != 0m && atual != novo)
        {
            var cultura = CultureInfo.GetCultureInfo("pt-BR");
            relatorio.Avisar($"Saldo inicial {de} trocado de R$ {atual.ToString("N2", cultura)} para R$ {novo.ToString("N2", cultura)}.");
        }
    }
}
