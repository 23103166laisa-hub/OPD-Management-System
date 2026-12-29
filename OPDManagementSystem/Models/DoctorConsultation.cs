using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models;

public class DoctorConsultation
{
    public int DoctorConsultationId { get; set; }

    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }

    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }

    [Required, StringLength(500)]
    public string ChiefComplaint { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Diagnosis { get; set; } = string.Empty;

    [Required, StringLength(3000)]
    public string ConsultationNotes { get; set; } = string.Empty;

    [StringLength(1000)]
    public string Prescription { get; set; } = string.Empty;

    // Tests the doctor asks the patient to do, such as CBC, ECG, or CT scan (one per line).
    [StringLength(1000)]
    public string TestsAdvised { get; set; } = string.Empty;

    [StringLength(1000)]
    public string FollowUpInstructions { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
