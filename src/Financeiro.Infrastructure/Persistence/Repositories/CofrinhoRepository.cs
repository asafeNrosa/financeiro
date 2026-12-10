using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class CofrinhoRepository(FinanceiroDbContext context) : EfRepository<Cofrinho>(context), ICofrinhoRepository;
