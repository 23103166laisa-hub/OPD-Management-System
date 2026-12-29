using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

// Removes the old token workflow: CheckedIn appointments become Approved, and the token columns are dropped.
[DbContext(typeof(OPDContext))]
[Migration("20261123120000_RemoveLegacyVisitTokens")]
public partial class RemoveLegacyVisitTokens : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE [Appointments] SET [Status] = 'Approved' WHERE [Status] = 'CheckedIn';");
        migrationBuilder.DropColumn(name: "TokenNumber", table: "Appointments");
        migrationBuilder.DropColumn(name: "TokenIssuedAt", table: "Appointments");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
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
}
