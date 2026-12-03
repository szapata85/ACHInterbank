using Cfa.ACHInterbank.Application.DataBase;
using Cfa.ACHInterbank.Domain.Models.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Cfa.ACHInterbank.Persistence.DataBase;

[Scoped]
public sealed class UnitOfWork : IUnitOfWork
{
    private readonly AchDbContext _dbContext;

    public UnitOfWork(AchDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<T> ExecuteInTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct = default)
        => CatalogWriteTransaction.RunAsync(_dbContext, action, ct);

    public Task<int> CommitAsync(CancellationToken cancellationToken = default)
    {
        return _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> CommitCatalogAsync(CancellationToken ct = default)
    {
        try { return await _dbContext.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException ex)
        {
            _dbContext.ChangeTracker.Clear();
            throw new ConcurrentStateWriteConflictException(ex);
        }
        catch (DbUpdateException ex) when (IsCatalogUniqueViolation(ex))
        {
            _dbContext.ChangeTracker.Clear();
            throw new IdempotentWriteConflictException(ex);
        }
        catch (DbUpdateException ex) when (IsCatalogIntegrityViolation(ex))
        {
            _dbContext.ChangeTracker.Clear();
            throw new CatalogIntegrityWriteConflictException(ex);
        }
    }

    private static bool IsCatalogUniqueViolation(Exception exception)
    {
        for (Exception? ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }
                || ex is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation }) return true;
            if (ex.GetType().GetProperty("SqliteExtendedErrorCode")?.GetValue(ex) is 1555 or 2067) return true;
        }
        return false;
    }

    private static bool IsCatalogIntegrityViolation(Exception exception)
    {
        for (Exception? ex = exception; ex is not null; ex = ex.InnerException)
        {
            if (ex is Microsoft.Data.SqlClient.SqlException { Number: 547 }
                || ex is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.ForeignKeyViolation or Npgsql.PostgresErrorCodes.CheckViolation }) return true;
            if (ex.GetType().GetProperty("SqliteExtendedErrorCode")?.GetValue(ex) is 787 or 275) return true;
        }
        return false;
    }

    public async Task<int> CommitIdempotentAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (RelationalDatabaseExceptionClassifier.IsUniqueViolation(ex))
        {
            _dbContext.ChangeTracker.Clear();
            throw new IdempotentWriteConflictException(ex);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _dbContext.ChangeTracker.Clear();
            throw new ConcurrentStateWriteConflictException(ex);
        }
    }
}
