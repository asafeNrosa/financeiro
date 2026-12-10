using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class EntradaRepository(FinanceiroDbContext context) : EfRepository<Entrada>(context), IEntradaRepository;
