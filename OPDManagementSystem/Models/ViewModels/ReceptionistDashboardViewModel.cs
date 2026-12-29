namespace OPDManagementSystem.Models.ViewModels;

public class ReceptionistDashboardViewModel
{
    public DateOnly SelectedDate { get; set; }
    public string? SearchTerm { get; set; }
    public List<Appointment> Appointments { get; set; } = new();
    public int PendingApprovalCount { get; set; }
    public int ApprovedCount { get; set; }

    // FEATURE 33: Booked and Approved appointments after the shown date (next days, next month...).
    public DateOnly UpcomingFrom { get; set; }
    public List<Appointment> UpcomingAppointments { get; set; } = new();
    public int UpcomingTotal { get; set; }
    public const int UpcomingLimit = 300;
}
