namespace OPDManagementSystem.Models.ViewModels;

public class AppointmentFormViewModel
{
    public int? DepartmentId { get; set; }
    public int? DoctorId { get; set; }
    public int? AppointmentSlotId { get; set; }
    public int? PatientId { get; set; }
    public DateOnly? AppointmentDate { get; set; }
    public int? RescheduleAppointmentId { get; set; }
    public string? CurrentAppointmentText { get; set; }

    // FEATURE 30: 20% advance by bKash or Nagad (only when booking, not when rescheduling).
    public string? PaymentMethod { get; set; }
    public string? SenderNumber { get; set; }
    public string? TransactionId { get; set; }

    public List<Department> Departments { get; set; } = new();
    public List<Doctor> Doctors { get; set; } = new();
    public List<patient> FamilyMembers { get; set; } = new();
    public List<AppointmentSlot> DaySlots { get; set; } = new();
}
