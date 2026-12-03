using Cfa.ACHInterbank.Api.Controllers;
using Cfa.ACHInterbank.Application.ACH.Models;
using Cfa.ACHInterbank.Application.ACH.Services;
using Cfa.ACHInterbank.Domain.Entities.Transactions.Enums;
using Cfa.ACHInterbank.Domain.Models.ACH;
using Cfa.ACHInterbank.Persistence.ACH.Services.Implementation;
using Cfa.ACHInterbank.Persistence.DataBase;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Cfa.ACHInterbank.Tests;

public class OperationalCatalogAvailabilityTests
{
    [Fact]
    public async Task Admission_RejectsInactiveAndMissingTypes_AndAcceptsReactivation()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new AchDbContext(new DbContextOptionsBuilder<AchDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var controller = new CatalogTypesController(new CatalogTypesService(new CatalogTypesRepository(db), new UnitOfWork(db)));
        await OperationalCatalogAdmission.EnsureOriginAsync(db, TransactionTypeEnum.Debit, AccountTypeEnum.Savings, true, default);
        Assert.IsType<NoContentResult>(await controller.Delete("account-types", "2"));
        await Assert.ThrowsAsync<ArgumentException>(() => OperationalCatalogAdmission.EnsureOriginAsync(db, TransactionTypeEnum.Debit, AccountTypeEnum.Savings, false, default));
        Assert.IsType<OkObjectResult>(await controller.Update("account-types", "2", new() { Code = "2", Name = "Cuenta de ahorros", IsActive = true }));
        Assert.IsType<NoContentResult>(await controller.Delete("transaction-types", "3"));
        await Assert.ThrowsAsync<ArgumentException>(() => OperationalCatalogAdmission.EnsureOriginAsync(db, TransactionTypeEnum.Debit, AccountTypeEnum.Savings, true, default));
        await OperationalCatalogAdmission.EnsureOriginAsync(db, TransactionTypeEnum.Debit, AccountTypeEnum.Savings, false, default);
        await Assert.ThrowsAsync<ArgumentException>(() => OperationalCatalogAdmission.EnsureAccountAsync(db, (AccountTypeEnum)0, default));
    }

    [Fact]
    public async Task ActivePolicyPreventsDeactivation()
    {
        await using var db = new AchDbContext(new DbContextOptionsBuilder<AchDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await db.Database.EnsureCreatedAsync();
        db.AchTransactionTypePolicies.Add(new AchTransactionTypePolicy { TransactionType = "Debit", IsActive = true });
        await db.SaveChangesAsync();
        var controller = new CatalogTypesController(new CatalogTypesService(new CatalogTypesRepository(db), new UnitOfWork(db)));
        Assert.IsType<ConflictObjectResult>(await controller.Delete("transaction-types", "2"));
        Assert.True((await db.TransactionTypes.SingleAsync(x => x.Code == "2")).IsActive);
        Assert.IsType<ConflictObjectResult>(await controller.Update("transaction-types", "2", new() { Name = "Débito", IsActive = false }));
    }

    [Fact]
    public void MissingAccountTypeDoesNotDefaultToChecking()
    {
        Assert.Equal((AccountTypeEnum)0, new AchTransactionRequest().AccountType);
        Assert.Equal((AccountTypeEnum)0, new BulkAchTransactionItemRequest().AccountType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AvailabilityMigration_GeneratesBothDirections(bool sqlServer)
    {
        var options = new DbContextOptionsBuilder<AchDbContext>();
        if (sqlServer) options.UseSqlServer("Server=localhost;Database=CatalogTest;Integrated Security=true;TrustServerCertificate=true", x => x.MigrationsAssembly("Cfa.ACHInterbank.Persistence.Migrations.SqlServer"));
        else options.UseNpgsql("Host=localhost;Database=catalog_test;Username=test");
        using var db = new AchDbContext(options.Options);
        const string previous = "20261201160000_AddTransactionTypeCatalog";
        const string current = "20261202180000_OperationalCatalogAvailability";
        Assert.Contains(current, db.Database.GetMigrations());
        var migrator = db.GetService<IMigrator>();
        var up = migrator.GenerateScript(previous, current);
        Assert.Contains("IsActive", up);
        Assert.Contains("AccountTypes", up);
        Assert.Contains("TransactionTypes", up);
        Assert.Contains("Cuenta de ahorros", up);
        Assert.Contains("DROP COLUMN", migrator.GenerateScript(current, previous));
    }
}
