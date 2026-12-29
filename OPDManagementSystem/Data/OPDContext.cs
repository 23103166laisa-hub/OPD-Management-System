using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Data;

public class OPDContext : IdentityDbContext
{
    public OPDContext(DbContextOptions<OPDContext> options)
        : base(options)
    {
    }

    public DbSet<patient> Patients { get; set; } = null!;
    public DbSet<Department> Departments { get; set; } = null!;
    public DbSet<Doctor> Doctors { get; set; } = null!;
    public DbSet<Room> Rooms { get; set; } = null!;
    public DbSet<AppointmentSlot> AppointmentSlots { get; set; } = null!;
    public DbSet<Appointment> Appointments { get; set; } = null!;
    public DbSet<PatientMedicalRecord> PatientMedicalRecords { get; set; } = null!;
    public DbSet<DoctorConsultation> DoctorConsultations { get; set; } = null!;
    public DbSet<PatientMedicalRecordFile> PatientMedicalRecordFiles { get; set; } = null!;
    public DbSet<Bill> Bills { get; set; } = null!;
    public DbSet<AdvancePayment> AdvancePayments { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Keep the Identity key columns consistent in both runtime and EF design-time models.
        modelBuilder.Entity<IdentityUserLogin<string>>()
            .Property(login => login.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserLogin<string>>()
            .Property(login => login.ProviderKey).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>()
            .Property(token => token.LoginProvider).HasMaxLength(128);
        modelBuilder.Entity<IdentityUserToken<string>>()
            .Property(token => token.Name).HasMaxLength(128);

        modelBuilder.Entity<patient>()
            .HasOne<IdentityUser>()
            .WithMany()
            .HasForeignKey(nameof(patient.IdentityUserId))
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<patient>()
            .HasIndex(p => p.IdentityUserId)
            .HasFilter("[IdentityUserId] IS NOT NULL");

        modelBuilder.Entity<Department>().HasIndex(d => d.Name).IsUnique();
        modelBuilder.Entity<Doctor>()
            .HasOne(d => d.Department).WithMany(d => d.Doctors)
            .HasForeignKey(d => d.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Doctor>()
            .HasIndex(d => d.IdentityUserId).IsUnique()
            .HasFilter("[IdentityUserId] IS NOT NULL");
        modelBuilder.Entity<Room>()
            .HasOne(r => r.Department).WithMany(d => d.Rooms)
            .HasForeignKey(r => r.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AppointmentSlot>()
            .HasOne(s => s.Doctor).WithMany(d => d.Slots)
            .HasForeignKey(s => s.DoctorId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AppointmentSlot>()
            .HasOne(s => s.Room).WithMany(r => r.Slots)
            .HasForeignKey(s => s.RoomId).OnDelete(DeleteBehavior.Restrict);
        // FEATURE 01: Database rule - only one slot for the same doctor, room and start time.
        modelBuilder.Entity<AppointmentSlot>()
            .HasIndex(s => new { s.DoctorId, s.RoomId, s.StartsAt }).IsUnique();
        modelBuilder.Entity<Appointment>()
            .HasOne(a => a.Patient).WithMany()
            .HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Appointment>()
            .HasOne(a => a.Slot).WithMany()
            .HasForeignKey(a => a.AppointmentSlotId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Appointment>()
            .Property(a => a.Status).HasMaxLength(20).HasDefaultValue(AppointmentStatuses.Booked);
        modelBuilder.Entity<PatientMedicalRecord>()
            .HasOne(r => r.Patient).WithMany()
            .HasForeignKey(r => r.PatientId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<PatientMedicalRecord>()
            .Property(r => r.RecordType).HasMaxLength(30).IsRequired();
        modelBuilder.Entity<PatientMedicalRecord>()
            .Property(r => r.Title).HasMaxLength(150).IsRequired();
        modelBuilder.Entity<PatientMedicalRecord>()
            .Property(r => r.Summary).HasMaxLength(1000);
        modelBuilder.Entity<PatientMedicalRecord>()
            .HasIndex(r => new { r.AppointmentId, r.RecordType }).IsUnique()
            .HasFilter("[AppointmentId] IS NOT NULL");
        modelBuilder.Entity<PatientMedicalRecord>()
            .Property(r => r.ReportFileName).HasMaxLength(255);
        // One PDF per record. Deleting the record deletes its file too.
        modelBuilder.Entity<PatientMedicalRecordFile>()
            .HasKey(f => f.PatientMedicalRecordId);
        modelBuilder.Entity<PatientMedicalRecordFile>()
            .HasOne(f => f.Record).WithOne(r => r.ReportFile)
            .HasForeignKey<PatientMedicalRecordFile>(f => f.PatientMedicalRecordId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DoctorConsultation>()
            .HasOne(c => c.Appointment).WithOne()
            .HasForeignKey<DoctorConsultation>(c => c.AppointmentId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<DoctorConsultation>()
            .HasOne(c => c.Doctor).WithMany()
            .HasForeignKey(c => c.DoctorId).OnDelete(DeleteBehavior.Restrict);
        // FEATURE 19: Database rule - one bill per appointment, and a paid visit cannot be deleted.
        modelBuilder.Entity<Bill>()
            .HasOne(b => b.Appointment).WithOne(a => a.Bill)
            .HasForeignKey<Bill>(b => b.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Bill>()
            .Property(b => b.Amount).HasPrecision(10, 2);
        // FEATURE 29: Doctor fee in Tk.
        modelBuilder.Entity<Doctor>()
            .Property(d => d.ConsultationFee).HasPrecision(10, 2).HasDefaultValue(1000m);
        // FEATURE 30: Database rule - one advance per appointment, and one TrxID can be used only once.
        modelBuilder.Entity<AdvancePayment>()
            .HasOne(p => p.Appointment).WithOne(a => a.Advance)
            .HasForeignKey<AdvancePayment>(p => p.AppointmentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AdvancePayment>()
            .HasIndex(p => p.TransactionId).IsUnique();
        modelBuilder.Entity<AdvancePayment>()
            .Property(p => p.Amount).HasPrecision(10, 2);
        modelBuilder.Entity<AdvancePayment>()
            .Property(p => p.ConsultationFee).HasPrecision(10, 2);
    }
}
