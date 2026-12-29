using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

// Lab and radiology reports are now uploaded as PDF files.
// Adds the file name to PatientMedicalRecords and a PatientMedicalRecordFiles table for the PDF bytes.
[DbContext(typeof(OPDContext))]
[Migration("20261125090000_AddMedicalReportPdfFiles")]
public partial class AddMedicalReportPdfFiles : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ReportFileName",
            table: "PatientMedicalRecords",
            type: "nvarchar(255)",
            maxLength: 255,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "PatientMedicalRecordFiles",
            columns: table => new
            {
                PatientMedicalRecordId = table.Column<int>(type: "int", nullable: false),
                Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PatientMedicalRecordFiles", x => x.PatientMedicalRecordId);
                table.ForeignKey(
                    name: "FK_PatientMedicalRecordFiles_PatientMedicalRecords_PatientMedicalRecordId",
                    column: x => x.PatientMedicalRecordId,
                    principalTable: "PatientMedicalRecords",
                    principalColumn: "PatientMedicalRecordId",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "PatientMedicalRecordFiles");
        migrationBuilder.DropColumn(name: "ReportFileName", table: "PatientMedicalRecords");
    }
}
