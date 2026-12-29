using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models;

public class PatientMedicalRecord
{
    public int PatientMedicalRecordId { get; set; }

    public int PatientId { get; set; }
    public patient? Patient { get; set; }

    // Set for prescriptions generated from a doctor's appointment.
    public int? AppointmentId { get; set; }

    [Required, StringLength(30)]
    public string RecordType { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Summary { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Original name of the uploaded PDF for lab and radiology reports; null when the record has no file.
    [StringLength(255)]
    public string? ReportFileName { get; set; }

    // FEATURE 38: When reception gave the printed lab report to the patient, and which staff account did it.
    // Both are null while the report is still waiting at the desk.
    public DateTime? CollectedAt { get; set; }

    [StringLength(256)]
    public string? HandedOverBy { get; set; }

    // The PDF bytes live in a separate table so record lists do not load the files.
    public PatientMedicalRecordFile? ReportFile { get; set; }
}

public class PatientMedicalRecordFile
{
    // Same value as the record's key (one file per record).
    public int PatientMedicalRecordId { get; set; }
    public PatientMedicalRecord? Record { get; set; }

    public byte[] Content { get; set; } = Array.Empty<byte>();
}

public static class PatientRecordTypes
{
    public const string Prescription = "Prescription";
    public const string Medicine = "Medicine";
    public const string LabReport = "Lab Report";
    public const string RadiologyReport = "Radiology Report";
    // Created from the doctor's consultation, like the prescription.
    public const string TestsAdvised = "Tests Advised";
}
