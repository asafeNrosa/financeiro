using Financeiro.Application.Errors;
using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Application.Categorias;

/// <summary>RF-01 e B-05: listar, criar, renomear, desativar e reativar categorias (D-25, D-67).</summary>
public sealed class CategoriaService(ICategoriaRepository repository)
{
    public const string NomeRepetidoMessage = "Já existe uma categoria com esse nome.";

    public async Task<IReadOnlyList<CategoriaResponse>> ListarAsync(bool somenteAtivas, CancellationToken cancellationToken = default)
    {
        var categorias = await repository.ListAsync(somenteAtivas, cancellationToken);
        return categorias.Select(CategoriaResponse.De).ToList();
    }

    public async Task<CategoriaResponse> CriarAsync(CategoriaRequest request, CancellationToken cancellationToken = default)
    {
        var categoria = Categoria.Criar(request.Nome);
        await GarantirNomeUnicoAsync(categoria.Nome, exceptId: null, cancellationToken);

        await GravarAsync(() => repository.AddAsync(categoria, cancellationToken));
        return CategoriaResponse.De(categoria);
    }

    public async Task<CategoriaResponse> RenomearAsync(int id, CategoriaRequest request, CancellationToken cancellationToken = default)
    {
        var categoria = await ObterAsync(id, cancellationToken);
        categoria.Renomear(request.Nome);
        await GarantirNomeUnicoAsync(categoria.Nome, id, cancellationToken);

        await GravarAsync(() => repository.UpdateAsync(categoria, cancellationToken));
        return CategoriaResponse.De(categoria);
    }

    /// <summary>B-05: só marca a categoria como inativa; os lançamentos antigos continuam com ela.</summary>
    public async Task DesativarAsync(int id, CancellationToken cancellationToken = default)
    {
        var categoria = await ObterAsync(id, cancellationToken);
        if (!categoria.Ativa)
        {
            return;
        }

        categoria.Desativar();
        await repository.UpdateAsync(categoria, cancellationToken);
    }

    /// <summary>B-05 e CA-30: só marca a categoria como ativa; nenhum lançamento nem saldo muda (D-67).</summary>
    public async Task ReativarAsync(int id, CancellationToken cancellationToken = default)
    {
        var categoria = await ObterAsync(id, cancellationToken);
        if (categoria.Ativa)
        {
            return;
        }

        categoria.Reativar();
        await repository.UpdateAsync(categoria, cancellationToken);
    }

    private async Task<Categoria> ObterAsync(int id, CancellationToken cancellationToken) =>
        await repository.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException("Categoria não encontrada.");

    private async Task GarantirNomeUnicoAsync(string nome, int? exceptId, CancellationToken cancellationToken)
    {
        if (await repository.NameExistsAsync(nome, exceptId, cancellationToken))
        {
            throw new BusinessRuleException(NomeRepetidoMessage);
        }
    }

    /// <summary>D-25: a violação do índice único (por exemplo, gravações simultâneas) vira 422, e não 500.</summary>
    private static async Task GravarAsync(Func<Task> gravar)
    {
        try
        {
            await gravar();
        }
        catch (UniqueConstraintException)
        {
            throw new BusinessRuleException(NomeRepetidoMessage);
        }
    }
}
