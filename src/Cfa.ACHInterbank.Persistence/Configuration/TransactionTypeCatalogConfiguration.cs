using System.Globalization;
using Cfa.ACHInterbank.Domain.Entities.Transactions.Enums;
using Cfa.ACHInterbank.Domain.Models.ACH;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cfa.ACHInterbank.Persistence.Configuration;

internal sealed class TransactionTypeCatalogConfiguration : IEntityTypeConfiguration<TransactionTypeCatalog>
{
    public void Configure(EntityTypeBuilder<TransactionTypeCatalog> builder)
    {
        builder.ToTable("TransactionTypes");
        builder.HasKey(x => x.Code);
        builder.Property(x => x.Code).HasMaxLength(5).IsRequired();
        builder.Property(x => x.Name).HasMaxLength(100).IsRequired();
        builder.Property(x => x.Description).HasMaxLength(200);
        builder.Property(x => x.IsActive).IsConcurrencyToken();

        builder.HasData(
            new TransactionTypeCatalog { Code = Code(TransactionTypeEnum.Credit), Name = "Crédito" },
            new TransactionTypeCatalog { Code = Code(TransactionTypeEnum.Debit), Name = "Débito" },
            new TransactionTypeCatalog { Code = Code(TransactionTypeEnum.Prenotification), Name = "Prenotificación" },
            new TransactionTypeCatalog { Code = Code(TransactionTypeEnum.Reversal), Name = "Reversión" },
            new TransactionTypeCatalog { Code = Code(TransactionTypeEnum.Return), Name = "Devolución" });
    }

    private static string Code(TransactionTypeEnum value) => ((int)value).ToString(CultureInfo.InvariantCulture);
}
