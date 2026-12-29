using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

[DbContext(typeof(OPDContext))]
[Migration("20261110220000_ExpandPatientPortal")]
public partial class ExpandPatientPortal : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "IX_Patients_IdentityUserId", table: "Patients");

        migrationBuilder.AddColumn<string>(
            name: "Relationship", table: "Patients", type: "nvarchar(30)", maxLength: 30,
            nullable: false, defaultValue: "Self");

        migrationBuilder.CreateIndex(
            name: "IX_Patients_IdentityUserId", table: "Patients", column: "IdentityUserId",
            filter: "[IdentityUserId] IS NOT NULL");

        migrationBuilder.CreateTable(
            name: "PatientMedicalRecords",
            columns: table => new
            {
                PatientMedicalRecordId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                PatientId = table.Column<int>(type: "int", nullable: false),
                RecordType = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PatientMedicalRecords", x => x.PatientMedicalRecordId);
                table.ForeignKey("FK_PatientMedicalRecords_Patients_PatientId", x => x.PatientId, "Patients", "PatientId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_PatientMedicalRecords_PatientId", "PatientMedicalRecords", "PatientId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("PatientMedicalRecords");
        migrationBuilder.DropIndex(name: "IX_Patients_IdentityUserId", table: "Patients");
        migrationBuilder.DropColumn(name: "Relationship", table: "Patients");
        migrationBuilder.CreateIndex(
            name: "IX_Patients_IdentityUserId", table: "Patients", column: "IdentityUserId",
            unique: true, filter: "[IdentityUserId] IS NOT NULL");
    }
}
