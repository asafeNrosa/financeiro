using Financeiro.Domain.Entities;

namespace Financeiro.Application.Categorias;

/// <summary>Corpo de criar e renomear categoria (seção 5 do plano).</summary>
public sealed record CategoriaRequest(string? Nome);

/// <summary>Categoria devolvida pela API (D-25).</summary>
public sealed record CategoriaResponse(int Id, string Nome, bool Ativa)
{
    public static CategoriaResponse De(Categoria categoria) => new(categoria.Id, categoria.Nome, categoria.Ativa);
}
