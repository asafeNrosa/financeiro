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
/// RF-21, B-09, B-10 e D-49 a D-53: importa a planilha (saldos iniciais, cofrinhos, entradas, saídas e aportes) numa
/// única transação e devolve o relatório. Linha problemática é ignorada com o motivo, e as outras entram. O que uma
/// importação anterior já gravou não é gravado de novo nem alterado. O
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
    public const string ImportacaoSimultaneaMessage =
        "Outra importação gravou ao mesmo tempo. Nada desta foi gravado. Tente novamente.";
    public const string ChaveAntigaMessage =
        "Há lançamentos deste ano importados por uma versão anterior, que não permite reconhecê-los. Nada foi gravado. " +
        "Exclua esses lançamentos antes de importar de novo.";
    public const string ExcluidoVoltaAviso =
        "Lançamento excluído pelo app volta a ser criado quando a planilha é importada de novo: ele aparece como " +
        "importado, e não há como distingui-lo de uma linha nova. Confira as linhas importadas.";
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
        var avisos = new List<string> { DataAviso, SemTransferenciasAviso };
        try
        {
            await unitOfWork.ExecuteInTransactionAsync(
                async token => abas = await ImportarAbasAsync(ano, planilha, avisos, token), cancellationToken);
        }
        catch (Exception exception) when (exception is UniqueConstraintException or ConcurrentWriteException)
        {
            // B-10 e D-53: as duas leram o banco antes de qualquer uma gravar; o índice único só deixa uma terminar.
            throw new BusinessRuleException(ImportacaoSimultaneaMessage);
        }

        var relatorio = abas.Select(a => a.ParaResponse()).ToList();
        return new ImportacaoResponse(
            ano,
            relatorio.Sum(a => a.Lidas),
            relatorio.Sum(a => a.Importadas.Count),
            relatorio.Sum(a => a.JaImportadas.Count),
            relatorio.Sum(a => a.Divergentes.Count),
            relatorio.Sum(a => a.Ignoradas.Count),
            relatorio,
            avisos);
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
        int ano, PlanilhaLida planilha, List<string> avisos, CancellationToken cancellationToken)
    {
        var dashboard = new RelatorioDaAba("DASHBOARD");
        var abaCofrinhos = new RelatorioDaAba("COFRINHOS");
        var abaEntradas = new RelatorioDaAba("ENTRADAS");
        var abaSaidas = new RelatorioDaAba("SAÍDAS");

        // D-53: o que as importações anteriores deste ano gravaram, lido antes de gravar qualquer coisa.
        var entradasGravadas = DoAno(ano, await entradas.ListAsync(null, null, null, cancellationToken), e => e.OrigemImportacao);
        var saidasGravadas = DoAno(ano, await saidas.ListAsync(cancellationToken: cancellationToken), s => s.OrigemImportacao);
        var depositosGravados = DoAno(ano, await depositos.ListAsync(cancellationToken), d => d.OrigemImportacao);

        var ehAnoInicial = await ImportarSaldosDasContasAsync(ano, planilha, dashboard, cancellationToken);
        var cofrinhosPorNome = await ImportarCofrinhosAsync(planilha.Cofrinhos, ehAnoInicial, abaCofrinhos, cancellationToken);
        var criouLancamento = await ImportarEntradasAsync(
            ano, planilha.Entradas, cofrinhosPorNome, entradasGravadas, depositosGravados, abaEntradas, cancellationToken);
        criouLancamento |= await ImportarSaidasAsync(
            ano, planilha.Saidas, cofrinhosPorNome, saidasGravadas, abaSaidas, cancellationToken);
        criouLancamento |= await ImportarMovimentosDeCofrinhoAsync(
            ano, planilha.MovimentosDeCofrinho, cofrinhosPorNome, depositosGravados, abaSaidas, cancellationToken);

        if (criouLancamento && entradasGravadas.Count + saidasGravadas.Count + depositosGravados.Count > 0)
        {
            avisos.Add(ExcluidoVoltaAviso);
        }

        return [dashboard, abaCofrinhos, abaEntradas, abaSaidas];
    }

    /// <summary>Os lançamentos importados da planilha do <paramref name="ano"/>, pela chave; a data pode ter sido editada.</summary>
    private static Dictionary<string, T> DoAno<T>(int ano, IReadOnlyList<T> lancamentos, Func<T, string?> origem)
    {
        var doAno = lancamentos
            .Where(l => origem(l)?.StartsWith(ChavesDeOrigem.Prefixo(ano), StringComparison.Ordinal) == true)
            .ToDictionary(l => origem(l)!, StringComparer.Ordinal);

        // D-53: a chave da T-37 incluía o valor; ignorá-la duplicaria o que ela identifica.
        return doAno.Keys.All(chave => ChavesDeOrigem.TentarSeparar(chave, out _, out _))
            ? doAno
            : throw new BusinessRuleException(ChaveAntigaMessage);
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
                var gravado = pessoa == Pessoa.Ari ? atual?.SaldoInicialContaAri : atual?.SaldoInicialContaAsafe;
                if (valor == gravado)
                {
                    return Task.FromResult(ResultadoDaCelula.JaImportada);
                }

                lidos[pessoa] = valor;
                return Task.FromResult(ResultadoDaCelula.Importada);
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
                    var (completado, mudou) =
                        await CompletarCofrinhoAsync(existente.Id, daPlanilha, ehAnoInicial, relatorio, cancellationToken);
                    porNome[daPlanilha.Nome] = completado;
                    return mudou ? ResultadoDaCelula.Importada : ResultadoDaCelula.JaImportada;
                }

                // A comparação final é a do banco: uma colisão no índice derrubaria a transação inteira.
                if (await cofrinhos.NameExistsAsync(daPlanilha.Nome, null, cancellationToken))
                {
                    throw new LinhaIgnoradaException("Já existe um cofrinho com um nome equivalente.");
                }

                await cofrinhos.AddAsync(daPlanilha, cancellationToken);
                porNome.Add(daPlanilha.Nome, daPlanilha);
                relatorio.Avisar($"Cofrinho criado: \"{daPlanilha.Nome}\" ({daPlanilha.Titular}).");
                return ResultadoDaCelula.Importada;
            });
        }

        return porNome;
    }

    /// <summary>
    /// D-51: aplica o saldo inicial e preenche objetivo e meta vazios; nome e titular não mudam. Diz também se algo mudou
    /// (D-53).
    /// </summary>
    private async Task<(Cofrinho Cofrinho, bool Mudou)> CompletarCofrinhoAsync(
        int id, Cofrinho daPlanilha, bool ehAnoInicial, RelatorioDaAba relatorio, CancellationToken cancellationToken)
    {
        var cofrinho = (await cofrinhos.GetByIdAsync(id, cancellationToken))!;
        var antes = (cofrinho.SaldoInicial, cofrinho.Objetivo, cofrinho.Meta);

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
        var mudou = antes != (cofrinho.SaldoInicial, cofrinho.Objetivo, cofrinho.Meta);
        if (mudou)
        {
            await cofrinhos.UpdateAsync(cofrinho, cancellationToken);
        }

        return (cofrinho, mudou);
    }

    /// <summary>
    /// RF-09, RN-14 e D-51: entradas. Se a conta é um cofrinho, grava também o depósito nele. Devolve se criou algum
    /// lançamento.
    /// </summary>
    private async Task<bool> ImportarEntradasAsync(
        int ano,
        IReadOnlyList<LinhaMensal> linhas,
        Dictionary<string, Cofrinho> cofrinhosPorNome,
        Dictionary<string, Entrada> entradasGravadas,
        Dictionary<string, DepositoCofrinho> depositosGravados,
        RelatorioDaAba relatorio,
        CancellationToken cancellationToken)
    {
        // A chave diz a aba: os depósitos dos aportes não casam com nenhuma linha daqui.
        var gravadas = new LancamentosGravados<EntradaGravada>(
            ano, "entradas", linhas,
            entradasGravadas.Keys.Union(depositosGravados.Keys, StringComparer.Ordinal).Select(chave => (
                chave,
                new EntradaGravada(chave, entradasGravadas.GetValueOrDefault(chave), depositosGravados.GetValueOrDefault(chave)))),
            (linha, mes, gravada) => MesmaConta(linha, mes, gravada, cofrinhosPorNome),
            MesmoValor);

        return await ImportarMesesAsync(linhas, relatorio, async (linha, mes) =>
        {
            var descricao = linha.Descricao ?? throw new LinhaIgnoradaException(DescricaoVaziaMotivo);
            var valor = ValorDe(mes.Valor);
            if (gravadas.Buscar(linha, mes) is { } gravada)
            {
                return await ConferirEntradaAsync(linha, mes, gravada);
            }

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

            // Confere os dados antes de gerar a chave, que só numera o que entra.
            _ = CriarEntrada(null);
            var chave = gravadas.NovaChave(linha, mes);
            await entradas.AddAsync(CriarEntrada(chave), cancellationToken);
            if (cofrinho is not null)
            {
                await depositos.AddAsync(CriarDeposito(chave), cancellationToken);
                relatorio.Avisar(
                    $"{mes.Valor.Endereco}: entrada recebida no cofrinho \"{cofrinho.Nome}\", gravada como entrada na conta " +
                    $"de {pessoa} e depósito no cofrinho.");
            }

            return ResultadoDaCelula.Importada;
        });

        async Task<ResultadoDaCelula> ConferirEntradaAsync(LinhaMensal linha, CelulaDoMes mes, EntradaGravada gravada)
        {
            // B-03 e D-29: valor que não seria aceito numa linha nova é ignorado com motivo, e não divergente.
            _ = Entrada.Criar(DataDe(ano, mes.Mes), TipoEntrada.Outros, mes.Valor.Numero, Pessoa.Ari, linha.Descricao);
            if (!MesmoValor(mes.Valor, gravada) || !MesmaConta(linha, mes, gravada, cofrinhosPorNome))
            {
                return Divergente(mes, gravada, cofrinhosPorNome);
            }

            if (gravada.Entrada is not null)
            {
                return ResultadoDaCelula.JaImportada;
            }

            // D-53: só a entrada foi excluída pelo app; ela volta, e o depósito que ficou não é repetido.
            await entradas.AddAsync(
                Entrada.Criar(
                    DataDe(ano, mes.Mes), TextosDaPlanilha.TipoDaEntrada(linha.Descricao!, null), mes.Valor.Numero,
                    gravada.Deposito!.ContaOrigem, linha.Descricao, gravada.Chave),
                cancellationToken);
            relatorio.Avisar(
                $"{mes.Valor.Endereco}: a entrada tinha sido excluída pelo app e foi criada de novo; o depósito no cofrinho já existia.");
            return ResultadoDaCelula.Importada;
        }
    }

    private static bool MesmoValor(CelulaDeValor celula, EntradaGravada gravada) =>
        celula.Tipo == TipoDeCelula.Numero
        && (gravada.Entrada is null || gravada.Entrada.Valor == celula.Numero)
        && (gravada.Deposito is null || gravada.Deposito.Valor == celula.Numero);

    /// <summary>
    /// D-53: a entrada está na conta que a planilha indica? A entrada não guarda a forma, só a pessoa e, em VR e VT, o tipo;
    /// trocar PIX por Débito da mesma pessoa não muda a conta.
    /// </summary>
    private static bool MesmaConta(
        LinhaMensal linha, CelulaDoMes mes, EntradaGravada gravada, Dictionary<string, Cofrinho> cofrinhosPorNome)
    {
        var pessoa = gravada.Entrada?.Pessoa ?? gravada.Deposito!.ContaOrigem;
        Pessoa? doBloco = linha.Grupo is not null && TextosDaPlanilha.Pessoas.TryGetValue(linha.Grupo, out var lida) ? lida : null;
        if (doBloco is not null && doBloco != pessoa)
        {
            return false;
        }

        var (forma, cofrinho) = LerForma(mes.Forma, cofrinhosPorNome);
        if (cofrinho is not null)
        {
            return gravada.Deposito is { } deposito && deposito.CofrinhoId == cofrinho.Id && deposito.ContaOrigem == pessoa;
        }

        if (gravada.Deposito is not null || (mes.Forma is not null && forma is null) || (doBloco ?? forma?.Pessoa) is null)
        {
            return false;
        }

        return (forma?.Pessoa is null || forma.Pessoa == pessoa)
            && (Beneficio(gravada.Entrada!.Tipo) == Beneficio(TextosDaPlanilha.TipoDaEntrada(linha.Descricao ?? string.Empty, forma?.Forma)));

        static TipoEntrada? Beneficio(TipoEntrada tipo) => tipo is TipoEntrada.Vr or TipoEntrada.Vt ? tipo : null;
    }

    private static ResultadoDaCelula Divergente(
        CelulaDoMes mes, EntradaGravada gravada, Dictionary<string, Cofrinho> cofrinhosPorNome)
    {
        // Se um dos dois foi editado pelo app, mostra o que difere da planilha.
        var valor = gravada.Entrada is { } entrada && (gravada.Deposito is null || entrada.Valor != mes.Valor.Numero)
            ? entrada.Valor
            : gravada.Deposito!.Valor;
        var conta = gravada switch
        {
            { Entrada: null } => $"{NomeDoCofrinho(gravada.Deposito!.CofrinhoId, cofrinhosPorNome)} (só o depósito)",
            { Deposito: not null } => NomeDoCofrinho(gravada.Deposito.CofrinhoId, cofrinhosPorNome),
            { Entrada.Tipo: TipoEntrada.Vr } => TextosDaPlanilha.NomeDaForma(FormaPagamento.Vr, gravada.Entrada.Pessoa),
            { Entrada.Tipo: TipoEntrada.Vt } => TextosDaPlanilha.NomeDaForma(FormaPagamento.Vt, gravada.Entrada.Pessoa),
            _ when LerForma(mes.Forma, cofrinhosPorNome).Cofrinho is not null =>
                $"Conta de {gravada.Entrada.Pessoa}, sem depósito em cofrinho",
            _ => $"Conta de {gravada.Entrada.Pessoa}",
        };
        return ResultadoDaCelula.Divergente(valor, conta, mes.Forma);
    }

    /// <summary>
    /// RF-06 e D-50 a D-52: saídas individuais, sem série. Forma vazia é "A definir" (B-12). Devolve se criou alguma.
    /// </summary>
    private async Task<bool> ImportarSaidasAsync(
        int ano,
        IReadOnlyList<LinhaMensal> linhas,
        Dictionary<string, Cofrinho> cofrinhosPorNome,
        Dictionary<string, Saida> saidasGravadas,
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
        var linhasComAlias = new HashSet<int>();
        var novas = new List<Saida>();
        var gravadas = new LancamentosGravados<Saida>(
            ano, "saidas", linhas, saidasGravadas.Select(s => (s.Key, s.Value)),
            (_, mes, gravada) => MesmaForma(mes.Forma, gravada, cofrinhosPorNome),
            (celula, gravada) => celula.Tipo == TipoDeCelula.Numero && celula.Numero == gravada.Valor);

        var criouAlguma = await ImportarMesesAsync(linhas, relatorio, async (linha, mes) =>
        {
            var descricao = linha.Descricao ?? throw new LinhaIgnoradaException(DescricaoVaziaMotivo);
            if (descricao.Length > SaidaService.DescricaoMaxLength)
            {
                throw new LinhaIgnoradaException(
                    $"A descrição deve ter no máximo {SaidaService.DescricaoMaxLength} caracteres.");
            }

            var valor = ValorDe(mes.Valor);
            var data = DataDe(ano, mes.Mes);

            // Confere o valor antes de criar o cartão, para uma linha inválida não deixar cadastro sem uso.
            _ = Saida.Criar(data, 0, descricao, valor, FormaPagamento.ADefinir);

            // D-53: antes de olhar os cadastros, que podem ter sido desativados depois da importação.
            if (gravadas.Buscar(linha, mes) is { } gravada)
            {
                return gravada.Valor == valor && MesmaForma(mes.Forma, gravada, cofrinhosPorNome)
                    ? ResultadoDaCelula.JaImportada
                    : ResultadoDaCelula.Divergente(
                        gravada.Valor,
                        gravada.CofrinhoId is { } cofrinhoId
                            ? NomeDoCofrinho(cofrinhoId, cofrinhosPorNome)
                            : TextosDaPlanilha.NomeDaForma(gravada.FormaPagamento, gravada.Pessoa),
                        mes.Forma);
            }

            var (forma, cofrinho) = mes.Forma is null
                ? (new FormaDaPlanilha(FormaPagamento.ADefinir, null), null)
                : ResolverForma(mes.Forma, cofrinhosPorNome);
            if (cofrinho is { Titular: TitularCofrinho.Compartilhado })
            {
                throw new LinhaIgnoradaException(CompartilhadoSemPessoaMotivo);
            }

            var categoria = ObterCategoria(linha.Grupo, categoriasPorNome);
            var cartao = forma?.Forma == FormaPagamento.Credito
                ? await ObterCartaoAsync(forma.Pessoa!.Value, cartoesPorPessoa, relatorio, cancellationToken)
                : null;
            var chave = gravadas.NovaChave(linha, mes);

            novas.Add(CriarSaida(data, categoria.Id, descricao, valor, forma, cartao, cofrinho, chave));
            if (TextosDaPlanilha.BlocosDeCartao.Contains(linha.Grupo!))
            {
                paraExtras[linha.Grupo!] = paraExtras.GetValueOrDefault(linha.Grupo!) + 1;
            }
            else if (TextosDaPlanilha.AliasDeCategoria.ContainsKey(linha.Grupo!) && linhasComAlias.Add(linha.Linha))
            {
                // D-52: um aviso por linha da planilha, e não por mês.
                relatorio.Avisar(
                    $"Linha {linha.Linha}: categoria \"{linha.Grupo}\" importada como \"{categoria.Nome}\".");
            }

            return ResultadoDaCelula.Importada;
        });

        await saidas.AddRangeAsync(novas, cancellationToken);
        foreach (var (bloco, quantidade) in paraExtras)
        {
            relatorio.Avisar(
                $"{quantidade} lançamento(s) do bloco {bloco} foram para a categoria {TextosDaPlanilha.CategoriaExtras}.");
        }

        return criouAlguma;
    }

    /// <summary>
    /// D-53: a saída tem a forma que a planilha indica? O cartão não é comparado: a planilha só diz de quem é o crédito.
    /// </summary>
    private static bool MesmaForma(string? texto, Saida gravada, Dictionary<string, Cofrinho> cofrinhosPorNome)
    {
        if (texto is null)
        {
            return gravada.FormaPagamento == FormaPagamento.ADefinir;
        }

        var (forma, cofrinho) = LerForma(texto, cofrinhosPorNome);
        return cofrinho is not null
            ? gravada.CofrinhoId == cofrinho.Id
            : forma is not null
                && gravada.FormaPagamento == forma.Forma
                && (forma.Pessoa is null || gravada.Pessoa == forma.Pessoa);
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

    /// <summary>RF-10 e D-50: aporte vira depósito, da conta do titular do cofrinho; resgate não é suportado. Devolve se criou algum.</summary>
    private async Task<bool> ImportarMovimentosDeCofrinhoAsync(
        int ano,
        IReadOnlyList<LinhaMensal> linhas,
        Dictionary<string, Cofrinho> cofrinhosPorNome,
        Dictionary<string, DepositoCofrinho> depositosGravados,
        RelatorioDaAba relatorio,
        CancellationToken cancellationToken)
    {
        // Todo aporte do mês tem a mesma descrição: o que separa um do outro é o cofrinho.
        var gravados = new LancamentosGravados<DepositoCofrinho>(
            ano, "saidas", linhas, depositosGravados.Select(d => (d.Key, d.Value)),
            (_, mes, gravado) => LerForma(mes.Forma, cofrinhosPorNome).Cofrinho?.Id == gravado.CofrinhoId,
            (celula, gravado) => celula.Tipo == TipoDeCelula.Numero && celula.Numero == gravado.Valor);

        return await ImportarMesesAsync(linhas, relatorio, async (linha, mes) =>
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
            if (gravados.Buscar(linha, mes) is { } gravado)
            {
                _ = DepositoCofrinho.Criar(gravado.Data, valor, gravado.CofrinhoId, gravado.ContaOrigem);
                return gravado.Valor == valor && LerForma(mes.Forma, cofrinhosPorNome).Cofrinho?.Id == gravado.CofrinhoId
                    ? ResultadoDaCelula.JaImportada
                    : ResultadoDaCelula.Divergente(
                        gravado.Valor, NomeDoCofrinho(gravado.CofrinhoId, cofrinhosPorNome), mes.Forma);
            }

            var nome = mes.Forma ?? throw new LinhaIgnoradaException("Cofrinho não informado.");
            var cofrinho = ObterCofrinhoAtivo(nome, cofrinhosPorNome) ?? throw CofrinhoInexistente(nome);
            if (cofrinho.Titular == TitularCofrinho.Compartilhado)
            {
                throw new LinhaIgnoradaException(CompartilhadoSemPessoaMotivo);
            }

            DepositoCofrinho Criar(string? chave) =>
                DepositoCofrinho.CriarNoCofrinho(DataDe(ano, mes.Mes), valor, cofrinho, null, chave);

            _ = Criar(null);
            await depositos.AddAsync(Criar(gravados.NovaChave(linha, mes)), cancellationToken);
            return ResultadoDaCelula.Importada;
        });
    }

    /// <summary>Passa por todas as células de valor das linhas; as vazias ou com zero não entram no relatório (D-50).</summary>
    /// <returns>Se alguma célula criou um lançamento.</returns>
    private static async Task<bool> ImportarMesesAsync(
        IReadOnlyList<LinhaMensal> linhas,
        RelatorioDaAba relatorio,
        Func<LinhaMensal, CelulaDoMes, Task<ResultadoDaCelula>> importar)
    {
        var criou = false;
        foreach (var linha in linhas)
        {
            foreach (var mes in linha.Meses.Where(m => !m.Valor.SemValor))
            {
                criou |= await ImportarCelulaAsync(
                    relatorio, linha.Linha, mes.Valor, mes.Mes, linha.Descricao, () => importar(linha, mes));
            }
        }

        return criou;
    }

    /// <summary>B-09: o que não pode ser importado vira uma linha ignorada, com o motivo, e a importação segue.</summary>
    /// <returns>Se a célula gravou algo.</returns>
    private static async Task<bool> ImportarCelulaAsync(
        RelatorioDaAba relatorio,
        int linha,
        CelulaDeValor celula,
        int? mes,
        string? descricao,
        Func<Task<ResultadoDaCelula>> importar)
    {
        relatorio.Lida();
        try
        {
            var resultado = await importar();
            relatorio.Registrar(linha, celula, mes, descricao, resultado);
            return resultado.Gravou;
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

        return false;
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
        var lida = LerForma(texto, cofrinhosPorNome);
        if (lida.Cofrinho is { Ativo: false })
        {
            throw new LinhaIgnoradaException(SaidaService.CofrinhoDesativadoMessage);
        }

        if (lida is not (null, null))
        {
            return lida;
        }

        throw texto.Contains("cofrinho", StringComparison.OrdinalIgnoreCase)
            ? CofrinhoInexistente(texto)
            : new LinhaIgnoradaException($"Forma desconhecida: \"{texto}\".");
    }

    /// <summary>O mesmo que <see cref="ResolverForma"/>, mas sem recusar: os dois vêm nulos se o texto não é conhecido.</summary>
    private static (FormaDaPlanilha? Forma, Cofrinho? Cofrinho) LerForma(
        string? texto, Dictionary<string, Cofrinho> cofrinhosPorNome) =>
        texto is null ? (null, null)
        : TextosDaPlanilha.Formas.TryGetValue(texto, out var forma) ? (forma, null)
        : (null, cofrinhosPorNome.GetValueOrDefault(texto));

    private static string NomeDoCofrinho(int id, Dictionary<string, Cofrinho> cofrinhosPorNome) =>
        cofrinhosPorNome.Values.FirstOrDefault(c => c.Id == id)?.Nome ?? $"Cofrinho {id}";

    private static Cofrinho? ObterCofrinhoAtivo(string nome, Dictionary<string, Cofrinho> cofrinhosPorNome)
    {
        var cofrinho = cofrinhosPorNome.GetValueOrDefault(nome);
        return cofrinho is { Ativo: false }
            ? throw new LinhaIgnoradaException(SaidaService.CofrinhoDesativadoMessage)
            : cofrinho;
    }

    private static LinhaIgnoradaException CofrinhoInexistente(string nome) => new($"Cofrinho inexistente: \"{nome}\".");

    /// <summary>D-50 e D-52: categoria do bloco, com o alias e os blocos de cartão (Extras). Nenhuma é criada.</summary>
    private static Categoria ObterCategoria(string? bloco, Dictionary<string, Categoria> porNome)
    {
        if (bloco is null)
        {
            throw new LinhaIgnoradaException("Categoria vazia.");
        }

        var nome = TextosDaPlanilha.BlocosDeCartao.Contains(bloco)
            ? TextosDaPlanilha.CategoriaExtras
            : TextosDaPlanilha.AliasDeCategoria.GetValueOrDefault(bloco, bloco);

        if (!porNome.TryGetValue(nome, out var categoria))
        {
            throw new LinhaIgnoradaException($"Categoria desconhecida: \"{bloco}\".");
        }

        return categoria.Ativa ? categoria : throw new LinhaIgnoradaException(SaidaService.CategoriaDesativadaMessage);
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
