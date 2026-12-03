using System.Globalization;
using Cfa.ACHInterbank.Domain.Entities.Transactions.Enums;
using Cfa.ACHInterbank.Persistence.DataBase;
using Microsoft.EntityFrameworkCore;

namespace Cfa.ACHInterbank.Persistence.ACH.Services.Implementation;

internal static class OperationalCatalogAdmission
{
    internal static async Task EnsureAccountAsync(AchDbContext context, AccountTypeEnum type, CancellationToken ct)
    {
        var code = ((int)type).ToString(CultureInfo.InvariantCulture);
        if (!Enum.IsDefined(type) || (await OperationalCatalogLocks.AccountAsync(context, code, false, ct))?.IsActive != true)
            throw new ArgumentException("El tipo de cuenta no existe o está inactivo.", nameof(type));
    }

    internal static async Task EnsureTransactionAsync(AchDbContext context, TransactionTypeEnum type, CancellationToken ct)
    {
        var code = ((int)type).ToString(CultureInfo.InvariantCulture);
        if (!Enum.IsDefined(type) || (await OperationalCatalogLocks.TransactionAsync(context, code, false, ct))?.IsActive != true)
            throw new ArgumentException("El tipo de transacción no existe o está inactivo.", nameof(type));
    }

    internal static async Task EnsureOriginAsync(AchDbContext context, TransactionTypeEnum type, AccountTypeEnum account, bool isPrenotification, CancellationToken ct)
    {
        foreach (var transactionType in (isPrenotification ? new[] { type, TransactionTypeEnum.Prenotification } : new[] { type }).Distinct().OrderBy(x => (int)x))
            await EnsureTransactionAsync(context, transactionType, ct);
        await EnsureAccountAsync(context, account, ct);
    }
}
