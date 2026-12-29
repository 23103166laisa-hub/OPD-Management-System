using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

// FEATURE 23: Adds the daily patient limit that the admin sets for each doctor. Existing doctors get 5.
[DbContext(typeof(OPDContext))]
[Migration("20261206090000_AddDoctorDailyPatientLimit")]
public partial class AddDoctorDailyPatientLimit : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DailyPatientLimit",
            table: "Doctors",
            type: "int",
            nullable: false,
            defaultValue: 5);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "DailyPatientLimit", table: "Doctors");
    }
}
