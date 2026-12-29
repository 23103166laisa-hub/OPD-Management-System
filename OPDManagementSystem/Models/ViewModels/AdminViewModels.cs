using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace OPDManagementSystem.Models.ViewModels;

// FEATURE 20-28: View models for the admin (hospital head) pages.

public class AdminDashboardViewModel
{
    public DateOnly Today { get; set; }
    public int TodayTotal { get; set; }
    public int TodayBooked { get; set; }
    public int TodayApproved { get; set; }
    public int TodayCompleted { get; set; }
    public int TodayCancelled { get; set; }
    public int TodaySlots { get; set; }
    public int TodaySlotsBooked { get; set; }
    public int TodayDailyLimitTotal { get; set; }
    public decimal TodayCollection { get; set; }
    public int TodayBills { get; set; }
    public int WaitingForPayment { get; set; }
    public int PatientCount { get; set; }
    public int DoctorCount { get; set; }
    public int ActiveDoctorCount { get; set; }
    public int ReceptionistCount { get; set; }
    public int BillingStaffCount { get; set; }
    public List<AdminDepartmentTodayRow> Departments { get; set; } = [];
}

public class AdminDepartmentTodayRow
{
    public string Name { get; set; } = string.Empty;
    public int ActiveDoctors { get; set; }
    public int Appointments { get; set; }
    public int Completed { get; set; }
}

public class AdminAppointmentsViewModel
{
    public const int PageSize = 50;
    // true: all dates (the "All appointments" tab, or a search). false: one date.
    public bool AllDates { get; set; }
    public int Total { get; set; }
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public DateOnly? Date { get; set; }
    public int? DepartmentId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public List<Appointment> Appointments { get; set; } = [];
    public List<Department> Departments { get; set; } = [];
    public static readonly string[] Statuses =
        [AppointmentStatuses.Booked, AppointmentStatuses.Approved, AppointmentStatuses.Completed, AppointmentStatuses.Cancelled];
}

public class AdminSlotsViewModel
{
    public DateOnly SelectedDate { get; set; }
    public int? DepartmentId { get; set; }
    public List<Department> Departments { get; set; } = [];
    public List<AdminDoctorDayRow> Doctors { get; set; } = [];
    public int TotalSlots => Doctors.Sum(d => d.Slots.Count);
    public int BookedSlots => Doctors.Sum(d => d.Slots.Count(s => s.Appointment is not null));
    public int TotalPatients => Doctors.Sum(d => d.PatientCount);
}

public class AdminDoctorDayRow
{
    public Doctor Doctor { get; set; } = null!;
    public int PatientCount { get; set; }
    public List<AdminSlotCell> Slots { get; set; } = [];
    public bool IsFull => PatientCount >= Doctor.DailyPatientLimit;
}

public class AdminSlotCell
{
    public DateTime StartsAt { get; set; }
    // The active (not cancelled) appointment on this time, or null when the time is free.
    public Appointment? Appointment { get; set; }
}

public class AdminDailyLimitsViewModel
{
    public int? DepartmentId { get; set; }
    public List<Department> Departments { get; set; } = [];
    public List<Doctor> Doctors { get; set; } = [];
}

public class AdminDoctorsViewModel
{
    public int? DepartmentId { get; set; }
    public List<Department> Departments { get; set; } = [];
    public List<Department> Shown { get; set; } = [];
    // Doctor's IdentityUserId -> login email.
    public Dictionary<string, string> LoginEmails { get; set; } = [];
    // DoctorId -> number of upcoming Booked/Approved appointments.
    public Dictionary<int, int> UpcomingCounts { get; set; } = [];
}

public class AdminDoctorFormViewModel
{
    [Required(ErrorMessage = "Enter the doctor's name."), StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the specialty."), StringLength(120)]
    public string Specialty { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a department.")]
    [Display(Name = "Department")]
    public int? DepartmentId { get; set; }

    [Range(1, 20, ErrorMessage = "Daily patient limit must be between 1 and 20.")]
    [Display(Name = "Patients per day")]
    public int DailyPatientLimit { get; set; } = 5;

    // FEATURE 29: Consultation fee in Tk.
    [Range(100, 100000, ErrorMessage = "The consultation fee must be between 100 and 100,000 Tk.")]
    [Display(Name = "Consultation fee (Tk)")]
    public decimal ConsultationFee { get; set; } = 1000;

    // Optional on Add doctor: give both to create the doctor's login at the same time.
    [EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(256)]
    [Display(Name = "Login email (optional)")]
    public string? Email { get; set; }

    [DataType(DataType.Password), MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    [Display(Name = "Password (optional)")]
    public string? Password { get; set; }

    [BindNever, ValidateNever]
    public List<Department> Departments { get; set; } = [];
}

public class AdminAccountFormViewModel
{
    // Add a Receptionist or BillingStaff (Role), or set a new password for an existing account (UserId).
    public string? Role { get; set; }
    public string? UserId { get; set; }

    [Required(ErrorMessage = "Enter the email address."), EmailAddress(ErrorMessage = "Enter a valid email address."), StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a password."), DataType(DataType.Password), MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the password again."), DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [BindNever, ValidateNever]
    public string Heading { get; set; } = string.Empty;
    [BindNever, ValidateNever]
    public bool IsReset => !string.IsNullOrEmpty(UserId);
}

public class AdminStaffViewModel
{
    public string Role { get; set; } = string.Empty;
    public string RoleTitle => Role == "BillingStaff" ? "Billing staff" : "Receptionists";
    public List<AdminStaffRow> Staff { get; set; } = [];
}

public class AdminStaffRow
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsDisabled { get; set; }
}

public class AdminPatientsViewModel
{
    public string? Search { get; set; }
    public List<AdminPatientRow> Patients { get; set; } = [];
}

public class AdminPatientRow
{
    public patient Patient { get; set; } = null!;
    public string? AccountEmail { get; set; }
    public int TotalVisits { get; set; }
    public int CompletedVisits { get; set; }
    public DateTime? NextVisit { get; set; }
}

public class AdminCollectionsViewModel
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public List<Bill> Bills { get; set; } = [];
    // FEATURE 32: Verified 20% advances (checked by reception in these dates).
    public List<AdvancePayment> Advances { get; set; } = [];
    public decimal BillTotal => Bills.Sum(b => b.Amount);
    public decimal AdvanceTotal => Advances.Sum(a => a.Amount);
    public decimal Total => BillTotal + AdvanceTotal;
    public List<AdminCollectionRow> ByDoctor { get; set; } = [];

    // The patient cancelled or did not come: the doctor keeps the advance.
    public static bool IsKeptAdvance(AdvancePayment advance) =>
        advance.Appointment is { } a && (a.Status == AppointmentStatuses.Cancelled
            || ((a.Status == AppointmentStatuses.Booked || a.Status == AppointmentStatuses.Approved)
                && a.Slot is not null && a.Slot.StartsAt <= DateTime.Now));
}

public class AdminCollectionRow
{
    public int DoctorId { get; set; }
    public string Doctor { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public int Bills { get; set; }
    public decimal BillAmount { get; set; }
    public int Advances { get; set; }
    public decimal AdvanceAmount { get; set; }
    // FEATURE 32: Advances of patients who cancelled or did not come.
    public int KeptAdvances { get; set; }
    public decimal KeptAdvanceAmount { get; set; }
    public decimal Amount => BillAmount + AdvanceAmount;
}
