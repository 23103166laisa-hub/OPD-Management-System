using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

// Adds the "Tests advised" field (CBC, ECG, CT scan ...) to the doctor's consultation.
[DbContext(typeof(OPDContext))]
[Migration("20261127090000_AddConsultationTestsAdvised")]
public partial class AddConsultationTestsAdvised : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "TestsAdvised",
            table: "DoctorConsultations",
            type: "nvarchar(1000)",
            maxLength: 1000,
            nullable: false,
            defaultValue: "");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "TestsAdvised", table: "DoctorConsultations");
    }
}
