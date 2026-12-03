using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cfa.ACHInterbank.Persistence.DataBase.Migrations.Postgres;

public partial class AddTransactionTypeCatalog : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TransactionTypes",
            columns: table => new
            {
                Code = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
            },
            constraints: table => table.PrimaryKey("PK_TransactionTypes", x => x.Code));

        migrationBuilder.InsertData(
            table: "TransactionTypes",
            columns: new[] { "Code", "Name" },
            values: new object[,]
            {
                { "1", "Crédito" },
                { "2", "Débito" },
                { "3", "Prenotificación" },
                { "4", "Reversión" },
                { "5", "Devolución" }
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropTable(name: "TransactionTypes");
}
