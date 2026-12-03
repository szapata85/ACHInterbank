using Microsoft.EntityFrameworkCore;

namespace Cfa.ACHInterbank.Persistence.DataBase;

// Keep validation, row locks and writes in one database transaction. The caller
// owns any existing transaction. Use EF's configured retry strategy for a new one.
internal static class CatalogWriteTransaction
{
    internal static async Task<T> RunAsync<T>(AchDbContext context, Func<Task<T>> action, CancellationToken ct)
    {
        if (!context.Database.IsRelational() || context.Database.CurrentTransaction is not null)
            return await action();
        return await context.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await context.Database.BeginTransactionAsync(ct);
            try
            {
                var result = await action();
                await transaction.CommitAsync(ct);
                return result;
            }
            catch
            {
                context.ChangeTracker.Clear();
                throw;
            }
        });
    }
}
