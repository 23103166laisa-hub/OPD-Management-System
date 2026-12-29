namespace OPDManagementSystem.Models.ViewModels;

public class DoctorDashboardViewModel
{
    public Doctor Doctor { get; set; } = null!;
    public DateOnly? SelectedDate { get; set; }
    public List<Appointment> Appointments { get; set; } = new();

    // FEATURE 34: The day shown at the top (today by default), the patient search,
    // and this doctor's Booked/Approved appointments after that day.
    public DateOnly ShownDate { get; set; }
    public string? SearchTerm { get; set; }
    public DateOnly UpcomingFrom { get; set; }
    public List<Appointment> UpcomingAppointments { get; set; } = new();
    public int UpcomingTotal { get; set; }
    public const int UpcomingLimit = 300;
}
