namespace OPDManagementSystem.Models.ViewModels;

// FEATURE 38: Reception's "Lab reports" page.
public class ReceptionistLabReportsViewModel
{
    public const int Limit = 200;

    public string Status { get; set; } = "ready";
    public string? SearchTerm { get; set; }
    public int ReadyCount { get; set; }
    public int Total { get; set; }
    public List<PatientMedicalRecord> Reports { get; set; } = new();
    // Patients that match the search, to upload a new report for one of them.
    public List<patient> Patients { get; set; } = new();
}
