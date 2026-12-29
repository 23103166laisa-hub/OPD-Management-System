using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

// FEATURE 29-30: Adds the doctor's consultation fee (existing doctors get 1000 Tk)
// and the AdvancePayments table for the 20% advance paid when booking online.
[DbContext(typeof(OPDContext))]
[Migration("20261214090000_AddAdvancePayment")]
public partial class AddAdvancePayment : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "ConsultationFee",
            table: "Doctors",
            type: "decimal(10,2)",
            precision: 10,
            scale: 2,
            nullable: false,
            defaultValue: 1000m);

        migrationBuilder.CreateTable(
            name: "AdvancePayments",
            columns: table => new
            {
                AdvancePaymentId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AppointmentId = table.Column<int>(type: "int", nullable: false),
                ConsultationFee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                Amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                Method = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                SenderNumber = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                TransactionId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                CheckedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                CheckedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AdvancePayments", x => x.AdvancePaymentId);
                table.ForeignKey(
                    name: "FK_AdvancePayments_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalTable: "Appointments",
                    principalColumn: "AppointmentId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AdvancePayments_AppointmentId",
            table: "AdvancePayments",
            column: "AppointmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AdvancePayments_TransactionId",
            table: "AdvancePayments",
            column: "TransactionId",
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "AdvancePayments");
        migrationBuilder.DropColumn(name: "ConsultationFee", table: "Doctors");
    }
}
