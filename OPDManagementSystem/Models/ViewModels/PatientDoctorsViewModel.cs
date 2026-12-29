namespace OPDManagementSystem.Models.ViewModels;

public class PatientDoctorsViewModel
{
    public List<PatientDoctorVisit> Doctors { get; set; } = new();
}

public class PatientDoctorVisit
{
    public int DoctorId { get; set; }
    public string DoctorName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public DateTime? LastAppointment { get; set; }
}
