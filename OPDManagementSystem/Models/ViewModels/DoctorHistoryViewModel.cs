namespace OPDManagementSystem.Models.ViewModels;

public class DoctorHistoryViewModel
{
    public Doctor Doctor { get; set; } = null!;
    public List<DoctorConsultation> Consultations { get; set; } = [];
}
