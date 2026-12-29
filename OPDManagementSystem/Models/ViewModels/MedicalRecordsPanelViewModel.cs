namespace OPDManagementSystem.Models.ViewModels;

public class MedicalRecordsPanelViewModel
{
    public List<PatientMedicalRecord> Records { get; set; } = new();
    // Where the upload form posts. Leave empty for a read-only list (doctor page).
    public string FormController { get; set; } = string.Empty;
    public string FormAction { get; set; } = string.Empty;
    public int RouteId { get; set; }
    // Shows the collection and Delete buttons on reports (reception only).
    public bool AllowDelete { get; set; }

    public bool CanAdd => !string.IsNullOrEmpty(FormAction);
}
