using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cfa.ACHInterbank.Persistence.DataBase.Migrations.Postgres;

public partial class AddAccountTypeCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AccountTypes",
            columns: table => new
            {
                Code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_AccountTypes", x => x.Code));

        migrationBuilder.InsertData(
            table: "AccountTypes",
            columns: new[] { "Code", "Name" },
            values: new object[,]
            {
                { "1", "Cuenta corriente" },
                { "2", "Cuenta de ahorros" },
                { "3", "Depósito electrónico" }
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "AccountTypes");
}
