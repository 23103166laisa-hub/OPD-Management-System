namespace OPDManagementSystem.Models.ViewModels;

public class ReceptionistAvailabilityViewModel
{
    public DateOnly SelectedDate { get; set; }
    public int? DepartmentId { get; set; }
    public int? DoctorId { get; set; }
    public List<Department> Departments { get; set; } = new();
    public List<Doctor> Doctors { get; set; } = new();
    public List<AppointmentSlot> Slots { get; set; } = new();
}
