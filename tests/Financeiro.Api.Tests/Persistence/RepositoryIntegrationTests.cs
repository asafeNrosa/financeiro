using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>
/// T-17: repositórios gravando e lendo no banco <c>financeiro_test</c> do MariaDB (C-07, D-02, seção 6 do plano).
/// Cada teste começa com as tabelas vazias; a leitura usa outro escopo (outro DbContext), para vir do banco.
/// </summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class RepositoryIntegrationTests(TestDatabaseFixture database) : IAsyncLifetime, IDisposable
{
    private static readonly DateTimeOffset Agora = new(2027, 3, 15, 13, 45, 0, TimeSpan.Zero);

    private readonly ServiceProvider _services = database.CreateServices(new FixedTimeProvider(Agora));

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task T17_Saida_GravaELe_ComCentavosDatasECriadoEm()
    {
        var saida = Saida.Criar(
            new DateOnly(2027, 2, 28),
            categoriaId: 1,
            "Mercado fictício",
            1234.56m,
            FormaPagamento.Pix,
            pessoa: Pessoa.Asafe,
            vencimento: new DateOnly(2027, 3, 10));
        await Usar<ISaidaRepository>(r => r.AddAsync(saida));
        Assert.NotEqual(0, saida.Id);

        var lida = await Ler<ISaidaRepository, Saida>(r => r.GetByIdAsync(saida.Id));

        Assert.NotNull(lida);
        Assert.Equal(1234.56m, lida.Valor);
        Assert.Equal(new DateOnly(2027, 2, 28), lida.Data);
        Assert.Equal(new DateOnly(2027, 3, 10), lida.Vencimento);
        Assert.Equal(1, lida.CategoriaId);
        Assert.Equal("Mercado fictício", lida.Descricao);
        Assert.Equal(FormaPagamento.Pix, lida.FormaPagamento);
        Assert.Equal(Pessoa.Asafe, lida.Pessoa);
        Assert.Equal(SituacaoConta.Pendente, lida.Situacao);
        Assert.Equal(Agora.UtcDateTime, lida.CriadoEm);
        Assert.Equal(DateTimeKind.Utc, lida.CriadoEm.Kind);
    }

    [Fact]
    public async Task T17_Saida_ValorDeUmCentavo_EhPreservado()
    {
        var saida = Saida.Criar(new DateOnly(2027, 1, 1), 1, "Tarifa fictícia", 0.01m, FormaPagamento.Debito);
        await Usar<ISaidaRepository>(r => r.AddAsync(saida));

        var lida = await Ler<ISaidaRepository, Saida>(r => r.GetByIdAsync(saida.Id));

        Assert.NotNull(lida);
        Assert.Equal(0.01m, lida.Valor);
    }

    [Fact]
    public async Task T17_Entrada_GravaELe_ComCentavosDataECriadoEm()
    {
        var entrada = Entrada.Criar(new DateOnly(2027, 12, 31), TipoEntrada.SalarioFixo, 0.01m, Pessoa.Ari, "Entrada fictícia");
        await Usar<IEntradaRepository>(r => r.AddAsync(entrada));
        Assert.NotEqual(0, entrada.Id);

        var lida = await Ler<IEntradaRepository, Entrada>(r => r.GetByIdAsync(entrada.Id));

        Assert.NotNull(lida);
        Assert.Equal(0.01m, lida.Valor);
        Assert.Equal(new DateOnly(2027, 12, 31), lida.Data);
        Assert.Equal(TipoEntrada.SalarioFixo, lida.Tipo);
        Assert.Equal(Pessoa.Ari, lida.Pessoa);
        Assert.Equal("Entrada fictícia", lida.Descricao);
        Assert.Equal(Agora.UtcDateTime, lida.CriadoEm);
        Assert.Equal(DateTimeKind.Utc, lida.CriadoEm.Kind);
    }

    [Fact]
    public async Task T17_Cofrinho_GravaELe_ComCentavosECriadoEm()
    {
        var cofrinho = Cofrinho.Criar("Viagem fictícia", TitularCofrinho.Compartilhado, "Férias", 1234.56m, 0.01m);
        await Usar<ICofrinhoRepository>(r => r.AddAsync(cofrinho));
        Assert.NotEqual(0, cofrinho.Id);

        var lido = await Ler<ICofrinhoRepository, Cofrinho>(r => r.GetByIdAsync(cofrinho.Id));

        Assert.NotNull(lido);
        Assert.Equal(1234.56m, lido.SaldoInicial);
        Assert.Equal(0.01m, lido.Meta);
        Assert.Equal("Viagem fictícia", lido.Nome);
        Assert.Equal(TitularCofrinho.Compartilhado, lido.Titular);
        Assert.Equal("Férias", lido.Objetivo);
        Assert.Equal(cofrinho.Ativo, lido.Ativo);
        Assert.Equal(Agora.UtcDateTime, lido.CriadoEm);
        Assert.Equal(DateTimeKind.Utc, lido.CriadoEm.Kind);
    }

    [Fact]
    public async Task T17_IdInexistente_DevolveNuloSemExcecao()
    {
        const int idInexistente = 999_999;

        Assert.Null(await Ler<ISaidaRepository, Saida>(r => r.GetByIdAsync(idInexistente)));
        Assert.Null(await Ler<IEntradaRepository, Entrada>(r => r.GetByIdAsync(idInexistente)));
        Assert.Null(await Ler<ICofrinhoRepository, Cofrinho>(r => r.GetByIdAsync(idInexistente)));
    }

    [Fact]
    public async Task T17_ResetAsync_EsvaziaAsTabelasEntreOsTestes()
    {
        var entrada = Entrada.Criar(new DateOnly(2027, 5, 5), TipoEntrada.SalarioFixo, 10m, Pessoa.Asafe);
        await Usar<IEntradaRepository>(r => r.AddAsync(entrada));

        await database.ResetAsync();

        Assert.Null(await Ler<IEntradaRepository, Entrada>(r => r.GetByIdAsync(entrada.Id)));
    }

    private async Task Usar<TRepository>(Func<TRepository, Task> acao)
        where TRepository : notnull
    {
        await using var scope = _services.CreateAsyncScope();
        await acao(scope.ServiceProvider.GetRequiredService<TRepository>());
    }

    private async Task<TEntity?> Ler<TRepository, TEntity>(Func<TRepository, Task<TEntity?>> consulta)
        where TRepository : notnull
        where TEntity : class
    {
        await using var scope = _services.CreateAsyncScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<TRepository>());
    }
}
