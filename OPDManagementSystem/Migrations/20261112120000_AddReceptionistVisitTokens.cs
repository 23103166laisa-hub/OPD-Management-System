using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

[DbContext(typeof(OPDContext))]
[Migration("20261112120000_AddReceptionistVisitTokens")]
public partial class AddReceptionistVisitTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "TokenNumber",
            table: "Appointments",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "TokenIssuedAt",
            table: "Appointments",
            type: "datetime2",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "TokenNumber", table: "Appointments");
        migrationBuilder.DropColumn(name: "TokenIssuedAt", table: "Appointments");
    }
}
