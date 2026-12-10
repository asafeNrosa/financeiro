using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Financeiro.Api.Tests.Persistence;

/// <summary>T-18: mapeamento e repositório de <see cref="Categoria"/> no banco <c>financeiro_test</c> (D-25).</summary>
[Collection(TestDatabaseCollection.Name)]
public sealed class CategoriaPersistenceTests(TestDatabaseFixture database) : IAsyncLifetime, IDisposable
{
    private readonly ServiceProvider _services = database.CreateServices(TimeProvider.System);

    public Task InitializeAsync() => database.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    public void Dispose() => _services.Dispose();

    [Theory]
    [InlineData(typeof(Saida))]
    [InlineData(typeof(SerieSaida))]
    public void T18_CategoriaId_TemChaveEstrangeiraSemCascata(Type entidade)
    {
        using var context = database.CreateContext(TimeProvider.System);

        var chave = Assert.Single(
            context.Model.FindEntityType(entidade)!.GetForeignKeys(),
            fk => fk.PrincipalEntityType.ClrType == typeof(Categoria));

        Assert.Equal("CategoriaId", Assert.Single(chave.Properties).Name);
        Assert.Equal(Microsoft.EntityFrameworkCore.DeleteBehavior.Restrict, chave.DeleteBehavior);
    }

    [Theory]
    [InlineData("Veiculos")]
    [InlineData("CASA")]
    public async Task T18_Repositorio_NomeQueColideNoIndiceUnico_LancaUniqueConstraintException(string nome)
    {
        await using var scope = _services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ICategoriaRepository>();

        await Assert.ThrowsAsync<UniqueConstraintException>(() => repository.AddAsync(Categoria.Criar(nome)));
    }

    [Fact]
    public async Task T18_Repositorio_NameExists_IgnoraMaiusculasEAcentosEAPropriaCategoria()
    {
        await using var scope = _services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ICategoriaRepository>();

        Assert.True(await repository.NameExistsAsync("veiculos", exceptId: null));
        Assert.False(await repository.NameExistsAsync("veiculos", exceptId: 2));
        Assert.False(await repository.NameExistsAsync("Pets", exceptId: null));
    }

    [Fact]
    public async Task T18_Repositorio_GravaCategoriaComCriadoEm()
    {
        var categoria = Categoria.Criar("Pets");
        await using (var scope = _services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<ICategoriaRepository>().AddAsync(categoria);
        }

        await using (var scope = _services.CreateAsyncScope())
        {
            var lida = await scope.ServiceProvider.GetRequiredService<ICategoriaRepository>().GetByIdAsync(categoria.Id);
            Assert.NotNull(lida);
            Assert.Equal("Pets", lida.Nome);
            Assert.True(lida.Ativa);
            Assert.NotEqual(default, lida.CriadoEm);
        }
    }
}
