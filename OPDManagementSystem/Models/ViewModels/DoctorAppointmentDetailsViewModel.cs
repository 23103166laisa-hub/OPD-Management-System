using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace OPDManagementSystem.Models.ViewModels;

public class DoctorAppointmentDetailsViewModel
{
    // [BindNever]: never read from the form. [ValidateNever]: the controller loads these from the
    // database, so form validation must not mark them as missing.
    [BindNever, ValidateNever]
    public Appointment Appointment { get; set; } = null!;

    [BindNever, ValidateNever]
    public Doctor Doctor { get; set; } = null!;

    [Required, StringLength(500)]
    [Display(Name = "Chief complaint")]
    public string ChiefComplaint { get; set; } = string.Empty;

    [Required, StringLength(500)]
    [Display(Name = "Diagnosis")]
    public string Diagnosis { get; set; } = string.Empty;

    [Required, StringLength(3000)]
    [Display(Name = "Consultation notes")]
    public string ConsultationNotes { get; set; } = string.Empty;

    // Optional fields are "string?" so ASP.NET does not treat them as required
    // (non-nullable strings are required automatically when Nullable is enabled).
    [StringLength(1000)]
    [Display(Name = "Prescription (medicine, dose, frequency, duration)")]
    public string? Prescription { get; set; }

    [StringLength(1000)]
    [Display(Name = "Tests advised (investigations)")]
    public string? TestsAdvised { get; set; }

    [StringLength(1000)]
    [Display(Name = "Follow-up instructions")]
    public string? FollowUpInstructions { get; set; }

    [BindNever]
    public bool HasConsultation { get; set; }

    // FEATURE 36: False before the appointment day - the doctor can only look at the patient, not consult.
    [BindNever]
    public bool CanConsult { get; set; } = true;

    [BindNever, ValidateNever]
    public List<PatientMedicalRecord> PatientRecords { get; set; } = new();
}
