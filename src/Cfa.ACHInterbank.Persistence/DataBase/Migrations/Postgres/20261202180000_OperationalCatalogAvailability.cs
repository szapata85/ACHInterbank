using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cfa.ACHInterbank.Persistence.DataBase.Migrations.Postgres;

public partial class OperationalCatalogAvailability : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(name: "IsActive", table: "AccountTypes", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.UpdateData(table: "AccountTypes", keyColumn: "Code", keyValue: "1", column: "Name", value: "Cuenta corriente");
        migrationBuilder.Sql("INSERT INTO \"AccountTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('1','Cuenta corriente',false) ON CONFLICT (\"Code\") DO NOTHING;");
        migrationBuilder.UpdateData(table: "AccountTypes", keyColumn: "Code", keyValue: "2", column: "Name", value: "Cuenta de ahorros");
        migrationBuilder.Sql("INSERT INTO \"AccountTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('2','Cuenta de ahorros',false) ON CONFLICT (\"Code\") DO NOTHING;");
        migrationBuilder.UpdateData(table: "AccountTypes", keyColumn: "Code", keyValue: "3", column: "Name", value: "Depósito electrónico");
        migrationBuilder.Sql("INSERT INTO \"AccountTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('3','Depósito electrónico',false) ON CONFLICT (\"Code\") DO NOTHING;");
        migrationBuilder.AddColumn<bool>(name: "IsActive", table: "TransactionTypes", type: "boolean", nullable: false, defaultValue: true);
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "1", column: "Name", value: "Crédito");
        migrationBuilder.Sql("INSERT INTO \"TransactionTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('1','Crédito',false) ON CONFLICT (\"Code\") DO NOTHING;");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "2", column: "Name", value: "Débito");
        migrationBuilder.Sql("INSERT INTO \"TransactionTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('2','Débito',false) ON CONFLICT (\"Code\") DO NOTHING;");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "3", column: "Name", value: "Prenotificación");
        migrationBuilder.Sql("INSERT INTO \"TransactionTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('3','Prenotificación',false) ON CONFLICT (\"Code\") DO NOTHING;");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "4", column: "Name", value: "Reversión");
        migrationBuilder.Sql("INSERT INTO \"TransactionTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('4','Reversión',false) ON CONFLICT (\"Code\") DO NOTHING;");
        migrationBuilder.UpdateData(table: "TransactionTypes", keyColumn: "Code", keyValue: "5", column: "Name", value: "Devolución");
        migrationBuilder.Sql("INSERT INTO \"TransactionTypes\" (\"Code\",\"Name\",\"IsActive\") VALUES ('5','Devolución',false) ON CONFLICT (\"Code\") DO NOTHING;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "IsActive", table: "TransactionTypes");
        migrationBuilder.DropColumn(name: "IsActive", table: "AccountTypes");
    }
}
