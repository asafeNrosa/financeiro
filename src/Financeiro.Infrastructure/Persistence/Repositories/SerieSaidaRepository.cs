using Financeiro.Application.Repositories;
using Financeiro.Domain.Entities;

namespace Financeiro.Infrastructure.Persistence.Repositories;

internal sealed class SerieSaidaRepository(FinanceiroDbContext context) : EfRepository<SerieSaida>(context), ISerieSaidaRepository;
