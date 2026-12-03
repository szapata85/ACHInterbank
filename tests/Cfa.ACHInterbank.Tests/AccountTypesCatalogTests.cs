using Cfa.ACHInterbank.Api.Controllers;
using Cfa.ACHInterbank.Application.ACH.Models;
using Cfa.ACHInterbank.Application.ACH.Services;
using Cfa.ACHInterbank.Domain.Entities.Transactions.Enums;
using Cfa.ACHInterbank.Domain.Models.ACH;
using Cfa.ACHInterbank.Persistence.ACH.Services.Implementation;
using Cfa.ACHInterbank.Persistence.DataBase;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Cfa.ACHInterbank.Tests;

public sealed class AccountTypesCatalogTests
{
    [Fact]
    public async Task GetAccountTypes_ReturnsPersistedSeeds_AndSupportsCrudOfKnownCodes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = new AchDbContext(new DbContextOptionsBuilder<AchDbContext>()
            .UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();
        var repository = new CatalogTypesRepository(context);
        var service = new CatalogTypesService(repository, new UnitOfWork(context));
        var controller = new CatalogTypesController(service);

        var result = Assert.IsType<OkObjectResult>(await controller.GetAccountTypes());
        var items = Assert.IsAssignableFrom<IReadOnlyList<CatalogTypeItemDto>>(result.Value);
        Assert.Equal(new[] { "1", "2", "3" }, items.Select(x => x.Code).ToArray());
        Assert.Equal(new[] { "Cuenta corriente", "Cuenta de ahorros", "Depósito electrónico" },
            items.Select(x => x.Name).ToArray());
        Assert.Equal(Enum.GetValues<AccountTypeEnum>().Select(x => ((int)x).ToString()).ToArray(),
            items.Select(x => x.Code).ToArray());
        Assert.All(items, item => Assert.Null(item.Description));

        const string catalog = "account-types";
        Assert.IsType<ConflictObjectResult>(await controller.Create(catalog, new() { Code = "2", Name = "Duplicado" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Create(catalog, new() { Code = "4", Name = "Otro" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Create(catalog, new() { Code = "02", Name = "No canónico" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Update("ACCOUNT-TYPES", "1", new() { Code = "2", Name = "Otro" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(catalog, "2", new() { Name = new string('x', 101) }));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(catalog, "2", new() { Name = "Ahorros", Description = new string('x', 201) }));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(catalog, "2", new() { Code = "2", Name = "Cuenta corriente" }));
        Assert.IsType<OkObjectResult>(await controller.Update(catalog, "2", new() { Code = "2", Name = "Cuenta de ahorros", Description = "Prueba" }));
        context.ChangeTracker.Clear();
        Assert.Equal("Cuenta de ahorros", (await context.AccountTypes.SingleAsync(x => x.Code == "2")).Name);
        Assert.Equal("Prueba", (await service.GetAllAsync(catalog))[1].Description);
        Assert.IsType<NoContentResult>(await controller.Delete(catalog, "3"));
        Assert.IsType<NoContentResult>(await controller.Delete(catalog, "3"));
        Assert.False((await service.GetAllAsync(catalog)).Single(x => x.Code == "3").IsActive!.Value);
        Assert.IsType<ConflictObjectResult>(await controller.Create(catalog, new() { Code = "3", Name = "Depósito electrónico" }));
        Assert.IsType<OkObjectResult>(await controller.Update(catalog, "3", new() { Code = "3", Name = "Depósito electrónico", IsActive = true }));
        Assert.True((await service.GetAllAsync(catalog)).Single(x => x.Code == "3").IsActive!.Value);
        Assert.Equal(3, await context.AccountTypes.CountAsync());
        Assert.Equal(5, await context.TransactionTypes.CountAsync());
        Assert.NotEmpty(await service.GetAllAsync("person-types"));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAllAsync("unknown-catalog"));
    }

    [Fact]
    public async Task Delete_RejectsAccountTypeReferencedByActiveRestriction()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = new AchDbContext(new DbContextOptionsBuilder<AchDbContext>()
            .UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();
        context.CfaOperationalTransactionRestrictions.Add(new CfaOperationalTransactionRestriction
        {
            AllowedAccountTypes = [AccountTypeEnum.Savings], EffectiveFrom = DateTime.UnixEpoch,
            RowVersion = [1], IsActive = true
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var controller = new CatalogTypesController(new CatalogTypesService(new CatalogTypesRepository(context), new UnitOfWork(context)));
        Assert.IsType<ConflictObjectResult>(await controller.Delete("account-types", "2"));
        Assert.True(await context.AccountTypes.AnyAsync(x => x.Code == "2"));
        Assert.IsType<NoContentResult>(await controller.Delete("account-types", "3"));
    }

    [Theory]
    [InlineData("37", "2")]
    [InlineData("UNKNOWN", "1")]
    public async Task Delete_PreservesKnownOrUnclassifiableTransactionReferences(string transactionCode, string accountCode)
    {
        // InMemory deliberately isolates the reference check from unrelated transaction FKs.
        await using var context = new AchDbContext(new DbContextOptionsBuilder<AchDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await context.Database.EnsureCreatedAsync();
        context.AchTransactions.Add(new AchTransaction { TransactionCode = transactionCode, Reference = "TEST", TransactionExternalId = "TEST", SourceAccountNumber = "1", DestinationAccountNumber = "2", AchCycleId = "TEST" });
        await context.SaveChangesAsync();
        var controller = new CatalogTypesController(new CatalogTypesService(new CatalogTypesRepository(context), new UnitOfWork(context)));
        Assert.IsType<NoContentResult>(await controller.Delete("account-types", accountCode));
        Assert.False((await context.AccountTypes.SingleAsync(x => x.Code == accountCode)).IsActive);
        Assert.True(await context.AchTransactions.AnyAsync(x => x.TransactionCode == transactionCode));
    }

    [Fact]
    public async Task Delete_PreservesThirdPartyAccountReference()
    {
        await using var context = new AchDbContext(new DbContextOptionsBuilder<AchDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        await context.Database.EnsureCreatedAsync();
        context.ThirdPartyAccounts.Add(new ThirdPartyAccount { AccountType = AccountTypeEnum.ElectronicDeposits, AccountNumberNormalized = "123" });
        await context.SaveChangesAsync();
        var controller = new CatalogTypesController(new CatalogTypesService(new CatalogTypesRepository(context), new UnitOfWork(context)));
        Assert.IsType<NoContentResult>(await controller.Delete("account-types", "3"));
        Assert.False((await context.AccountTypes.SingleAsync(x => x.Code == "3")).IsActive);
        Assert.True(await context.ThirdPartyAccounts.AnyAsync(x => x.AccountType == AccountTypeEnum.ElectronicDeposits));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Migration_IsDiscoverable_AndGeneratesUpAndDownScripts(bool sqlServer)
    {
        var options = new DbContextOptionsBuilder<AchDbContext>();
        // Script generation only: no server connection is opened.
        if (sqlServer)
            options.UseSqlServer("Server=localhost;Database=AccountTypesTest;Integrated Security=true;TrustServerCertificate=true",
                sql => sql.MigrationsAssembly("Cfa.ACHInterbank.Persistence.Migrations.SqlServer"));
        else
            options.UseNpgsql("Host=localhost;Database=account_types_test;Username=test");
        using var context = new AchDbContext(options.Options);
        const string migration = "20261201153000_AddAccountTypeCatalog";
        var migrations = context.Database.GetMigrations().ToList();
        var index = migrations.IndexOf(migration);
        Assert.True(index > 0);
        var previous = migrations[index - 1];
        var migrator = context.GetService<IMigrator>();
        var up = migrator.GenerateScript(previous, migration);
        Assert.Contains("CREATE TABLE", up);
        Assert.Contains("AccountTypes", up);
        Assert.Contains("INSERT INTO", up);
        Assert.Contains("Cuenta corriente", up);
        Assert.Contains("Cuenta de ahorros", up);
        Assert.Contains("Depósito electrónico", up);
        var down = migrator.GenerateScript(migration, previous);
        Assert.Contains("DROP TABLE", down);
        Assert.Contains("AccountTypes", down);
    }

    [Fact]
    public void AccountTypesRoute_UsesReadPolicy_WithoutChangingGenericGetPolicy()
    {
        var method = typeof(CatalogTypesController).GetMethod(nameof(CatalogTypesController.GetAccountTypes))!;
        Assert.Equal("account-types", Assert.Single(method.GetCustomAttributes(typeof(HttpGetAttribute), false).Cast<HttpGetAttribute>()).Template);
        Assert.Equal("CanReadAccountTypes", Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>()).Policy);
        foreach (var name in new[] { nameof(CatalogTypesController.Create), nameof(CatalogTypesController.Update), nameof(CatalogTypesController.Delete) })
            Assert.Equal("CanManageAch", Assert.Single(typeof(CatalogTypesController).GetMethod(name)!.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>()).Policy);
        var generic = typeof(CatalogTypesController).GetMethod(nameof(CatalogTypesController.GetAll))!;
        Assert.Equal("CanManageAch", Assert.Single(generic.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>()).Policy);
    }
}
