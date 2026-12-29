using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

// Adds the Bills table for payments received by billing staff.
[DbContext(typeof(OPDContext))]
[Migration("20261202090000_AddBillingModule")]
public partial class AddBillingModule : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Bills",
            columns: table => new
            {
                BillId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AppointmentId = table.Column<int>(type: "int", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                PaidAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CollectedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Bills", x => x.BillId);
                table.ForeignKey(
                    name: "FK_Bills_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalTable: "Appointments",
                    principalColumn: "AppointmentId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Bills_AppointmentId",
            table: "Bills",
            column: "AppointmentId",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "Bills");
    }
}
