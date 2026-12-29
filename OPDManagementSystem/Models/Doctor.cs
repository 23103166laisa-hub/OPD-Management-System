using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models;

public class Doctor
{
    public int DoctorId { get; set; }
    [Required, StringLength(120)]
    public string Name { get; set; } = string.Empty;
    [Required, StringLength(120)]
    public string Specialty { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
    public Department? Department { get; set; }
    [StringLength(450)]
    public string? IdentityUserId { get; set; }
    public bool IsActive { get; set; } = true;
    // FEATURE 23: Set by the admin - how many patients this doctor can see in one day.
    [Range(1, 20)]
    public int DailyPatientLimit { get; set; } = 5;
    // FEATURE 29: Set by the admin - the doctor's consultation fee in Tk. The patient pays 20% of it when booking online.
    [Range(100, 100000)]
    public decimal ConsultationFee { get; set; } = 1000;
    public ICollection<AppointmentSlot> Slots { get; set; } = new List<AppointmentSlot>();
}
