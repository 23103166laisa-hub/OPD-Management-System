using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace OPDManagementSystem.Models;

// Rules for the printed lab and radiology reports that staff upload as PDF files.
public static class MedicalReportPdf
{
    public const long MaxBytes = 10 * 1024 * 1024; // 10 MB
    public const string ContentType = "application/pdf";

    public static bool IsReport(string? recordType) =>
        recordType == PatientRecordTypes.LabReport || recordType == PatientRecordTypes.RadiologyReport;

    // Checks the upload and returns the file bytes. On a problem it adds a model error and returns null.
    // FEATURE 14: PDF checks - file required, .pdf only, at most 10 MB, must start with %PDF-.
    public static async Task<byte[]?> ReadAsync(IFormFile? file, ModelStateDictionary modelState, string key)
    {
        if (file is null || file.Length == 0)
        {
            modelState.AddModelError(key, "Upload the printed report as a PDF file.");
            return null;
        }
        if (file.Length > MaxBytes)
        {
            modelState.AddModelError(key, "The PDF must be 10 MB or smaller.");
            return null;
        }
        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            modelState.AddModelError(key, "Only PDF files (.pdf) can be uploaded.");
            return null;
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer);
        var bytes = buffer.ToArray();

        // Every real PDF starts with "%PDF-". This stops renamed images or other files.
        if (bytes.Length < 5 || !bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8))
        {
            modelState.AddModelError(key, "The file is not a valid PDF.");
            return null;
        }
        return bytes;
    }

    // Keeps only the file name (no folder path) and limits its length.
    public static string SafeFileName(string fileName)
    {
        var name = Path.GetFileName(fileName ?? string.Empty).Trim();
        if (name.Length == 0) return "report.pdf";
        return name.Length <= 255 ? name : name[..200] + ".pdf";
    }
}
