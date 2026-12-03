using Cfa.ACHInterbank.Domain.Models.ACH;
using Microsoft.EntityFrameworkCore;

namespace Cfa.ACHInterbank.Persistence.DataBase;

internal static class OperationalCatalogLocks
{
    internal static async Task<AccountTypeCatalog?> AccountAsync(AchDbContext context, string code, bool exclusive, CancellationToken ct)
    {
        var set = context.AccountTypes;
        IQueryable<AccountTypeCatalog> query = set.Where(x => x.Code == code);
        if (context.Database.CurrentTransaction is not null)
        {
            if (context.Database.IsSqlServer())
                query = exclusive
                    ? set.FromSqlInterpolated($"SELECT * FROM [AccountTypes] WITH (XLOCK, HOLDLOCK) WHERE [Code] = {code}")
                    : set.FromSqlInterpolated($"SELECT * FROM [AccountTypes] WITH (HOLDLOCK) WHERE [Code] = {code}");
            else if (context.Database.IsNpgsql())
                query = exclusive
                    ? set.FromSqlInterpolated($"SELECT * FROM \"AccountTypes\" WHERE \"Code\" = {code} FOR UPDATE")
                    : set.FromSqlInterpolated($"SELECT * FROM \"AccountTypes\" WHERE \"Code\" = {code} FOR SHARE");
        }
        return (await query.AsNoTracking().ToListAsync(ct)).SingleOrDefault();
    }

    internal static async Task<TransactionTypeCatalog?> TransactionAsync(AchDbContext context, string code, bool exclusive, CancellationToken ct)
    {
        var set = context.TransactionTypes;
        IQueryable<TransactionTypeCatalog> query = set.Where(x => x.Code == code);
        if (context.Database.CurrentTransaction is not null)
        {
            if (context.Database.IsSqlServer())
                query = exclusive
                    ? set.FromSqlInterpolated($"SELECT * FROM [TransactionTypes] WITH (XLOCK, HOLDLOCK) WHERE [Code] = {code}")
                    : set.FromSqlInterpolated($"SELECT * FROM [TransactionTypes] WITH (HOLDLOCK) WHERE [Code] = {code}");
            else if (context.Database.IsNpgsql())
                query = exclusive
                    ? set.FromSqlInterpolated($"SELECT * FROM \"TransactionTypes\" WHERE \"Code\" = {code} FOR UPDATE")
                    : set.FromSqlInterpolated($"SELECT * FROM \"TransactionTypes\" WHERE \"Code\" = {code} FOR SHARE");
        }
        return (await query.AsNoTracking().ToListAsync(ct)).SingleOrDefault();
    }
}
