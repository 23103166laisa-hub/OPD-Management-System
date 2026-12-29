namespace OPDManagementSystem.Models.ViewModels;

public class ReceptionistAppointmentDetailsViewModel
{
    public Appointment Appointment { get; set; } = new();
    public string? PatientEmail { get; set; }
}
