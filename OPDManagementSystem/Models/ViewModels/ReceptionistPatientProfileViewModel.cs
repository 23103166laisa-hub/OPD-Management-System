namespace OPDManagementSystem.Models.ViewModels;

public class ReceptionistPatientProfileViewModel
{
    public patient Patient { get; set; } = new();
    public string? Email { get; set; }
    public List<Appointment> Appointments { get; set; } = new();
    public List<PatientMedicalRecord> Records { get; set; } = new();
}
