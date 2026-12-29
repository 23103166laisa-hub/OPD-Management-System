namespace OPDManagementSystem.Models.ViewModels;

public class PatientRecordsViewModel
{
    public string Section { get; set; } = "prescriptions";
    public List<PatientMedicalRecord> Records { get; set; } = new();
    public List<patient> FamilyMembers { get; set; } = new();

    // FEATURE 37: One card for each visit; its PDF has the medicines and the advised tests together.
    public List<PatientPrescriptionCard> Prescriptions { get; set; } = new();
}

public class PatientPrescriptionCard
{
    public int AppointmentId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public DateTime VisitDate { get; set; }
    public string Medicines { get; set; } = string.Empty;
    public string Tests { get; set; } = string.Empty;

    public string Contents => (Medicines.Trim().Length > 0, Tests.Trim().Length > 0) switch
    {
        (true, true) => "Medicines and tests advised",
        (true, false) => "Medicines",
        _ => "Tests advised"
    };
}
