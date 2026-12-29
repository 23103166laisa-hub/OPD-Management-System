using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

// FEATURE 38: Remembers when reception gave a printed lab report to the patient.
[DbContext(typeof(OPDContext))]
[Migration("20261215090000_AddLabReportCollection")]
public partial class AddLabReportCollection : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "CollectedAt",
            table: "PatientMedicalRecords",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "HandedOverBy",
            table: "PatientMedicalRecords",
            type: "nvarchar(256)",
            maxLength: 256,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "CollectedAt", table: "PatientMedicalRecords");
        migrationBuilder.DropColumn(name: "HandedOverBy", table: "PatientMedicalRecords");
    }
}
