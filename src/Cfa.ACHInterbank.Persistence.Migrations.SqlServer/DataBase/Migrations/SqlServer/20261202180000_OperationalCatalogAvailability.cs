using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cfa.ACHInterbank.Persistence.Migrations.SqlServer.DataBase.Migrations.SqlServer;

public partial class OperationalCatalogAvailability : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "IsActive", table: "AccountTypes", type: "bit", nullable: false, defaultValue: true);
        migrationBuilder.UpdateData(table: "AccountTypes", keyColumn: "Code", keyValue: "1", column: "Name", value: "Cuenta corriente");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [AccountTypes] WHERE [Code] = N'1') INSERT INTO [AccountTypes] ([Code],[Name],[IsActive]) VALUES (N'1',N'Cuenta corriente',0);");
        migrationBuilder.UpdateData(table: "AccountTypes", keyColumn: "Code", keyValue: "2", column: "Name", value: "Cuenta de ahorros");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [AccountTypes] WHERE [Code] = N'2') INSERT INTO [AccountTypes] ([Code],[Name],[IsActive]) VALUES (N'2',N'Cuenta de ahorros',0);");
        migrationBuilder.UpdateData(table: "AccountTypes", keyColumn: "Code", keyValue: "3", column: "Name", value: "Depósito electrónico");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [AccountTypes] WHERE [Code] = N'3') INSERT INTO [AccountTypes] ([Code],[Name],[IsActive]) VALUES (N'3',N'Depósito electrónico',0);");
        migrationBuilder.AddColumn<bool>(name: "IsActive", table: "TransactionTypes", type: "bit", nullable: false, defaultValue: true);
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "1", column: "Name", value: "Crédito");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [TransactionTypes] WHERE [Code] = N'1') INSERT INTO [TransactionTypes] ([Code],[Name],[IsActive]) VALUES (N'1',N'Crédito',0);");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "2", column: "Name", value: "Débito");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [TransactionTypes] WHERE [Code] = N'2') INSERT INTO [TransactionTypes] ([Code],[Name],[IsActive]) VALUES (N'2',N'Débito',0);");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "3", column: "Name", value: "Prenotificación");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [TransactionTypes] WHERE [Code] = N'3') INSERT INTO [TransactionTypes] ([Code],[Name],[IsActive]) VALUES (N'3',N'Prenotificación',0);");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "4", column: "Name", value: "Reversión");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [TransactionTypes] WHERE [Code] = N'4') INSERT INTO [TransactionTypes] ([Code],[Name],[IsActive]) VALUES (N'4',N'Reversión',0);");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "5", column: "Name", value: "Devolución");
        migrationBuilder.Sql("IF NOT EXISTS (SELECT 1 FROM [TransactionTypes] WHERE [Code] = N'5') INSERT INTO [TransactionTypes] ([Code],[Name],[IsActive]) VALUES (N'5',N'Devolución',0);");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "IsActive", table: "TransactionTypes");
        migrationBuilder.DropColumn(name: "IsActive", table: "AccountTypes");
    }
}
