using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models.ViewModels;

// Used by the receptionist to upload the printed lab reports as PDF files (FEATURE 14, 38).
// Prescriptions and advised tests are not added here; they come from the doctor's consultation form.
public class AddMedicalRecordViewModel
{
    [Required(ErrorMessage = "Enter the test name.")]
    [StringLength(150, ErrorMessage = "The title must be 150 characters or fewer.")]
    [Display(Name = "Title")]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "The details must be 1000 characters or fewer.")]
    [Display(Name = "Details")]
    public string? Summary { get; set; }

    [Display(Name = "Report PDF")]
    public IFormFile? ReportFile { get; set; }

    // Builds the record to save with its checked report PDF.
    public PatientMedicalRecord ToRecord(int patientId, byte[] reportPdf) => new()
    {
        PatientId = patientId,
        RecordType = PatientRecordTypes.LabReport,
        Title = Title.Trim(),
        Summary = string.IsNullOrWhiteSpace(Summary) ? null : Summary.Trim(),
        CreatedAt = DateTime.UtcNow,
        ReportFileName = MedicalReportPdf.SafeFileName(ReportFile!.FileName),
        ReportFile = new PatientMedicalRecordFile { Content = reportPdf }
    };
}
