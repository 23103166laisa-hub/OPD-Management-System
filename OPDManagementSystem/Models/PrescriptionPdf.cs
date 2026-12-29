using System.Globalization;

namespace OPDManagementSystem.Models;

// FEATURE 37: Makes the patient's prescription as a real A4 PDF file. No extra NuGet package is used.
// PdfWriter.cs does the drawing.
public static class PrescriptionPdf
{
    public const string ContentType = "application/pdf";

    public static string FileName(Appointment appointment) =>
        $"Prescription-{appointment.AppointmentId}-{appointment.Slot!.StartsAt:yyyy-MM-dd}.pdf";

    // The built-in PDF fonts have only English/Latin letters. When a prescription has other letters (such as Bangla)
    // the PDF must not be made, because a medicine name could come out wrong. The printable page is used instead.
    public static bool CanWrite(Appointment appointment, Doctor doctor, DoctorConsultation consultation) =>
        new[]
        {
            appointment.Patient?.Name, appointment.Patient?.Phone, doctor.Name, doctor.Specialty, doctor.Department?.Name,
            consultation.Diagnosis, consultation.Prescription, consultation.TestsAdvised, consultation.FollowUpInstructions
        }.All(text => Clean(text).All(c => c == '\n' || PdfWriter.IsSupported(c)));

    public static byte[] Create(Appointment appointment, Doctor doctor, DoctorConsultation consultation, byte[]? logoPng)
    {
        var pdf = new PdfWriter($"Prescription #{appointment.AppointmentId}", logoPng,
            "Take medicines only as your doctor advised. Keep this prescription for your next visit.");
        var visit = appointment.Slot!.StartsAt.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

        pdf.Letterhead("Comfort Hospital & Diagnostic Centre", "Outpatient Department", "PRESCRIPTION");
        pdf.DetailRow("Patient", appointment.Patient?.Name, "Phone", appointment.Patient?.Phone);
        pdf.DetailRow("Doctor", doctor.Name, "Visit date", visit);
        pdf.DetailRow("Specialty", doctor.Specialty, "Department", doctor.Department?.Name);
        pdf.DetailRow("Appointment", $"#{appointment.AppointmentId}", "", "");
        pdf.Rule();

        pdf.Section("Diagnosis", Lines(consultation.Diagnosis), numbered: false);
        pdf.Section("Rx - Medicines and instructions", Lines(consultation.Prescription), numbered: true);
        pdf.Section("Tests advised", Lines(consultation.TestsAdvised), numbered: true);
        pdf.Section("Follow-up / advice", Lines(consultation.FollowUpInstructions), numbered: false);
        pdf.Signature(doctor.Name, doctor.Specialty);
        return pdf.Save();
    }

    private static List<string> Lines(string? text) =>
        Clean(text).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

    private static string Clean(string? text) =>
        (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' ').Replace(' ', ' ');
}
