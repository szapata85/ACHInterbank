using Cfa.ACHInterbank.Api.Controllers;
using Cfa.ACHInterbank.Application.ACH.Models;
using Cfa.ACHInterbank.Application.ACH.Services;
using Cfa.ACHInterbank.Domain.Entities.Transactions.Enums;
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

public sealed class TransactionTypesCatalogTests
{
    [Fact]
    public async Task Catalog_UsesPersistedSeedsAndSupportsCrudOfKnownCodes()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var context = new AchDbContext(new DbContextOptionsBuilder<AchDbContext>()
            .UseSqlite(connection).Options);
        await context.Database.EnsureCreatedAsync();
        var service = new CatalogTypesService(new CatalogTypesRepository(context), new UnitOfWork(context));
        var controller = new CatalogTypesController(service);
        const string catalog = "transaction-types";

        var result = Assert.IsType<OkObjectResult>(await controller.GetTransactionTypes());
        var items = Assert.IsAssignableFrom<IReadOnlyList<CatalogTypeItemDto>>(result.Value);
        Assert.Equal(Enum.GetValues<TransactionTypeEnum>().Select(x => ((int)x).ToString()).ToArray(), items.Select(x => x.Code).ToArray());
        Assert.Equal(new[] { "Crédito", "Débito", "Prenotificación", "Reversión", "Devolución" }, items.Select(x => x.Name).ToArray());
        Assert.IsType<ConflictObjectResult>(await controller.Create(catalog, new() { Code = "5", Name = "Duplicado" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Create(catalog, new() { Code = "6", Name = "Desconocido" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Create(catalog, new() { Code = "05", Name = "No canónico" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(catalog, "5", new() { Code = "4", Name = "Otro" }));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(catalog, "5", new() { Name = new string('x', 101) }));
        Assert.IsType<BadRequestObjectResult>(await controller.Update(catalog, "5", new() { Code = "5", Name = "Crédito" }));
        Assert.IsType<OkObjectResult>(await controller.Update(catalog, "5", new() { Code = "5", Name = "Devolución", Description = "Prueba" }));
        context.ChangeTracker.Clear();
        Assert.Equal("Devolución", (await context.TransactionTypes.SingleAsync(x => x.Code == "5")).Name);
        Assert.Equal("Prueba", (await service.GetAllAsync(catalog)).Single(x => x.Code == "5").Description);
        Assert.IsType<NoContentResult>(await controller.Delete(catalog, "5"));
        Assert.IsType<NoContentResult>(await controller.Delete(catalog, "5"));
        Assert.False((await service.GetAllAsync(catalog)).Single(x => x.Code == "5").IsActive!.Value);
        Assert.IsType<ConflictObjectResult>(await controller.Create(catalog, new() { Code = "5", Name = "Devolución" }));
        Assert.IsType<OkObjectResult>(await controller.Update(catalog, "5", new() { Code = "5", Name = "Devolución", IsActive = true }));
        Assert.True((await service.GetAllAsync(catalog)).Single(x => x.Code == "5").IsActive!.Value);
        Assert.Equal(5, await context.TransactionTypes.CountAsync());
        Assert.Equal(3, await context.AccountTypes.CountAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Migration_IsDiscoverableAndGeneratesUpAndDownScripts(bool sqlServer)
    {
        var options = new DbContextOptionsBuilder<AchDbContext>();
        if (sqlServer)
            options.UseSqlServer("Server=localhost;Database=TransactionTypesTest;Integrated Security=true;TrustServerCertificate=true",
                sql => sql.MigrationsAssembly("Cfa.ACHInterbank.Persistence.Migrations.SqlServer"));
        else
            options.UseNpgsql("Host=localhost;Database=transaction_types_test;Username=test");
        using var context = new AchDbContext(options.Options);
        const string previous = "20261201153000_AddAccountTypeCatalog";
        const string migration = "20261201160000_AddTransactionTypeCatalog";
        Assert.Contains(migration, context.Database.GetMigrations());
        var migrator = context.GetService<IMigrator>();
        var up = migrator.GenerateScript(previous, migration);
        Assert.Contains("CREATE TABLE", up);
        Assert.Contains("TransactionTypes", up);
        Assert.Contains("INSERT INTO", up);
        foreach (var name in new[] { "Crédito", "Débito", "Prenotificación", "Reversión", "Devolución" })
            Assert.Contains(name, up);
        var down = migrator.GenerateScript(migration, previous);
        Assert.Contains("DROP TABLE", down);
        Assert.Contains("TransactionTypes", down);
    }

    [Fact]
    public void ReadAndMutationRoutes_KeepSeparatePolicies()
    {
        var controller = typeof(CatalogTypesController);
        var get = controller.GetMethod(nameof(CatalogTypesController.GetTransactionTypes))!;
        Assert.Equal("transaction-types", Assert.Single(get.GetCustomAttributes(typeof(HttpGetAttribute), false).Cast<HttpGetAttribute>()).Template);
        Assert.Equal("CanReadTransactionTypes", Assert.Single(get.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>()).Policy);
        foreach (var name in new[] { nameof(CatalogTypesController.Create), nameof(CatalogTypesController.Update), nameof(CatalogTypesController.Delete) })
            Assert.Equal("CanManageAch", Assert.Single(controller.GetMethod(name)!.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>()).Policy);
    }
}
