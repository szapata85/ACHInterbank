using System.Globalization;
using Cfa.ACHInterbank.Domain.Entities.Transactions.Enums;
using Cfa.ACHInterbank.Domain.Models.ACH;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cfa.ACHInterbank.Persistence.Configuration;

internal sealed class AccountTypeCatalogConfiguration : IEntityTypeConfiguration<AccountTypeCatalog>
{
    public void Configure(EntityTypeBuilder<AccountTypeCatalog> builder)
    {
        builder.ToTable("AccountTypes");
        builder.HasKey(x => x.Code);
        builder.Property(x => x.Code).HasMaxLength(5).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(200);
        builder.Property(x => x.IsActive).IsConcurrencyToken();

        builder.HasData(
            new AccountTypeCatalog { Code = Code(AccountTypeEnum.Checking), Name = "Cuenta corriente" },
            new AccountTypeCatalog { Code = Code(AccountTypeEnum.Savings), Name = "Cuenta de ahorros" },
            new AccountTypeCatalog { Code = Code(AccountTypeEnum.ElectronicDeposits), Name = "Depósito electrónico" });
    }

    private static string Code(AccountTypeEnum value) => ((int)value).ToString(CultureInfo.InvariantCulture);
}
