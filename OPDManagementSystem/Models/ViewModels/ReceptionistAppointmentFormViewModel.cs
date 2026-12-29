using System.ComponentModel.DataAnnotations;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Models.ViewModels;

public class ReceptionistAppointmentFormViewModel
{
    public int? AppointmentId { get; set; }
    public int? PatientId { get; set; }
    public bool IsNewPatient { get; set; }

    [StringLength(100)]
    public string NewPatientName { get; set; } = string.Empty;

    [Required(ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
    [RegularExpression(PhoneNumberRules.BangladeshMobilePattern, ErrorMessage = PhoneNumberRules.BangladeshMobileError)]
    public string NewPatientPhone { get; set; } = string.Empty;

    public int? DepartmentId { get; set; }
    public int? DoctorId { get; set; }
    public int? AppointmentSlotId { get; set; }
    public DateOnly? AppointmentDate { get; set; }
    public string? CurrentAppointmentText { get; set; }

    public List<patient> ExistingPatients { get; set; } = new();
    public List<Department> Departments { get; set; } = new();
    public List<Doctor> Doctors { get; set; } = new();
    public List<AppointmentSlot> DaySlots { get; set; } = new();
}
