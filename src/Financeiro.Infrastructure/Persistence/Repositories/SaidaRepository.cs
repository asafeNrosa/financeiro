using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class SaidaRepository(FinanceiroDbContext context) : EfRepository<Saida>(context), ISaidaRepository;
