using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OPDManagementSystem.Data;

#nullable disable

namespace OPDManagementSystem.Migrations;

[DbContext(typeof(OPDContext))]
[Migration("20261110120000_AddPatientSelfServiceModule")]
public partial class AddPatientSelfServiceModule : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "IdentityUserId", table: "Patients", type: "nvarchar(450)", maxLength: 450, nullable: true);

        migrationBuilder.CreateTable(
            name: "Departments",
            columns: table => new
            {
                DepartmentId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_Departments", x => x.DepartmentId));

        migrationBuilder.CreateTable(
            name: "Doctors",
            columns: table => new
            {
                DoctorId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Specialty = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Doctors", x => x.DoctorId);
                table.ForeignKey("FK_Doctors_Departments_DepartmentId", x => x.DepartmentId, "Departments", "DepartmentId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Rooms",
            columns: table => new
            {
                RoomId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                DepartmentId = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Rooms", x => x.RoomId);
                table.ForeignKey("FK_Rooms_Departments_DepartmentId", x => x.DepartmentId, "Departments", "DepartmentId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "AppointmentSlots",
            columns: table => new
            {
                AppointmentSlotId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                DoctorId = table.Column<int>(type: "int", nullable: false),
                RoomId = table.Column<int>(type: "int", nullable: false),
                StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                IsBooked = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AppointmentSlots", x => x.AppointmentSlotId);
                table.ForeignKey("FK_AppointmentSlots_Doctors_DoctorId", x => x.DoctorId, "Doctors", "DoctorId", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_AppointmentSlots_Rooms_RoomId", x => x.RoomId, "Rooms", "RoomId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Appointments",
            columns: table => new
            {
                AppointmentId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                PatientId = table.Column<int>(type: "int", nullable: false),
                AppointmentSlotId = table.Column<int>(type: "int", nullable: false),
                BookedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "Booked")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Appointments", x => x.AppointmentId);
                table.ForeignKey("FK_Appointments_AppointmentSlots_AppointmentSlotId", x => x.AppointmentSlotId, "AppointmentSlots", "AppointmentSlotId", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_Appointments_Patients_PatientId", x => x.PatientId, "Patients", "PatientId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_Patients_IdentityUserId", "Patients", "IdentityUserId", unique: true, filter: "[IdentityUserId] IS NOT NULL");
        migrationBuilder.AddForeignKey(
            name: "FK_Patients_AspNetUsers_IdentityUserId",
            table: "Patients",
            column: "IdentityUserId",
            principalTable: "AspNetUsers",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
        migrationBuilder.CreateIndex("IX_Departments_Name", "Departments", "Name", unique: true);
        migrationBuilder.CreateIndex("IX_Doctors_DepartmentId", "Doctors", "DepartmentId");
        migrationBuilder.CreateIndex("IX_Rooms_DepartmentId", "Rooms", "DepartmentId");
        migrationBuilder.CreateIndex("IX_AppointmentSlots_DoctorId_RoomId_StartsAt", "AppointmentSlots", new[] { "DoctorId", "RoomId", "StartsAt" }, unique: true);
        migrationBuilder.CreateIndex("IX_AppointmentSlots_RoomId", "AppointmentSlots", "RoomId");
        migrationBuilder.CreateIndex("IX_Appointments_AppointmentSlotId", "Appointments", "AppointmentSlotId");
        migrationBuilder.CreateIndex("IX_Appointments_PatientId", "Appointments", "PatientId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("Appointments");
        migrationBuilder.DropTable("AppointmentSlots");
        migrationBuilder.DropTable("Doctors");
        migrationBuilder.DropTable("Rooms");
        migrationBuilder.DropTable("Departments");
        migrationBuilder.DropForeignKey("FK_Patients_AspNetUsers_IdentityUserId", "Patients");
        migrationBuilder.DropIndex("IX_Patients_IdentityUserId", "Patients");
        migrationBuilder.DropColumn("IdentityUserId", "Patients");
    }
}
