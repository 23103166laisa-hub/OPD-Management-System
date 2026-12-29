using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OPDManagementSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddDoctorConsultationModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdentityUserId",
                table: "Doctors",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AppointmentId",
                table: "PatientMedicalRecords",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DoctorConsultations",
                columns: table => new
                {
                    DoctorConsultationId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AppointmentId = table.Column<int>(type: "int", nullable: false),
                    DoctorId = table.Column<int>(type: "int", nullable: false),
                    ChiefComplaint = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Diagnosis = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ConsultationNotes = table.Column<string>(type: "nvarchar(3000)", maxLength: 3000, nullable: false),
                    Prescription = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    FollowUpInstructions = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DoctorConsultations", x => x.DoctorConsultationId);
                    table.ForeignKey(
                        name: "FK_DoctorConsultations_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalTable: "Appointments",
                        principalColumn: "AppointmentId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DoctorConsultations_Doctors_DoctorId",
                        column: x => x.DoctorId,
                        principalTable: "Doctors",
                        principalColumn: "DoctorId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Doctors_IdentityUserId",
                table: "Doctors",
                column: "IdentityUserId",
                unique: true,
                filter: "[IdentityUserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PatientMedicalRecords_AppointmentId_RecordType",
                table: "PatientMedicalRecords",
                columns: new[] { "AppointmentId", "RecordType" },
                unique: true,
                filter: "[AppointmentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DoctorConsultations_AppointmentId",
                table: "DoctorConsultations",
                column: "AppointmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DoctorConsultations_DoctorId",
                table: "DoctorConsultations",
                column: "DoctorId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "DoctorConsultations");

            migrationBuilder.DropIndex(name: "IX_Doctors_IdentityUserId", table: "Doctors");
            migrationBuilder.DropIndex(name: "IX_PatientMedicalRecords_AppointmentId_RecordType", table: "PatientMedicalRecords");

            migrationBuilder.DropColumn(name: "IdentityUserId", table: "Doctors");
            migrationBuilder.DropColumn(name: "AppointmentId", table: "PatientMedicalRecords");
        }
    }
}
