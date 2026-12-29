namespace OPDManagementSystem.Models.ViewModels;

public class DoctorPrescriptionPrintViewModel
{
    public Appointment Appointment { get; set; } = null!;
    public Doctor Doctor { get; set; } = null!;
    public DoctorConsultation Consultation { get; set; } = null!;
}
