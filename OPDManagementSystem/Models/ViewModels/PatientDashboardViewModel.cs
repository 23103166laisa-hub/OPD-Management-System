namespace OPDManagementSystem.Models.ViewModels;

public class PatientDashboardViewModel
{
    public string PatientName { get; set; } = string.Empty;
    public int UpcomingAppointmentCount { get; set; }
    public List<Appointment> UpcomingAppointments { get; set; } = new();
    public List<patient> FamilyMembers { get; set; } = new();
    public int PrescriptionCount { get; set; }
    public int ReportCount { get; set; }
    public int MedicineCount { get; set; }
}
