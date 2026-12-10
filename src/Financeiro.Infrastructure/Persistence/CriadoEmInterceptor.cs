using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Financeiro.Infrastructure.Persistence;

/// <summary>
/// C-30: preenche <c>CriadoEm</c> (UTC) das entidades novas ao gravar. O relógio vem de
/// <see cref="TimeProvider"/>, para os testes controlarem o instante.
/// </summary>
public sealed class CriadoEmInterceptor(TimeProvider timeProvider) : SaveChangesInterceptor
{
    public const string PropertyName = "CriadoEm";

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        PreencherCriadoEm(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        PreencherCriadoEm(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public void PreencherCriadoEm(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var agora = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added && entry.Metadata.FindProperty(PropertyName) is not null)
            {
                entry.Property(PropertyName).CurrentValue = agora;
            }
        }
    }
}
