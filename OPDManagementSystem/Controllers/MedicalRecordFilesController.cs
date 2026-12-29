using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Controllers;

// Opens an uploaded lab or radiology report PDF in the browser, where it can be viewed, printed, or saved.
// Files are kept in the database, not in wwwroot, so only allowed users can open them.
[Authorize(Roles = "Patient,Receptionist,Doctor")]
public class MedicalRecordFilesController : Controller
{
    private readonly OPDContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public MedicalRecordFilesController(OPDContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // FEATURE 15: Opens a report PDF in the browser (view, print, save).
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Report(int id, bool download = false)
    {
        var record = await _context.PatientMedicalRecords.AsNoTracking()
            .Where(r => r.PatientMedicalRecordId == id && r.ReportFileName != null)
            .Select(r => new { r.PatientId, r.ReportFileName, PatientUserId = r.Patient!.IdentityUserId })
            .SingleOrDefaultAsync();
        // NotFound (not Forbid) so other people cannot tell whether a record exists.
        if (record is null || !await CanViewAsync(record.PatientId, record.PatientUserId)) return NotFound();

        var content = await _context.PatientMedicalRecordFiles.AsNoTracking()
            .Where(f => f.PatientMedicalRecordId == id)
            .Select(f => f.Content)
            .SingleOrDefaultAsync();
        if (content is null) return NotFound();

        // "inline" opens the PDF in the browser; "attachment" (download=true) saves the file.
        var disposition = new ContentDispositionHeaderValue(download ? "attachment" : "inline");
        disposition.SetHttpFileName(record.ReportFileName);
        Response.Headers.ContentDisposition = disposition.ToString();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(content, MedicalReportPdf.ContentType);
    }

    // FEATURE 37: The patient's prescription as a PDF. id = appointment number.
    // Opens in the browser; with download=true the browser saves the file.
    [HttpGet]
    [Authorize(Roles = "Patient")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Prescription(int id, [FromServices] IWebHostEnvironment environment, bool download = false)
    {
        // Only the patient's own and their family members' prescriptions (FEATURE 09).
        var userId = _userManager.GetUserId(User);
        var consultation = await _context.DoctorConsultations.AsNoTracking()
            .Include(c => c.Doctor!).ThenInclude(d => d.Department)
            .Include(c => c.Appointment!).ThenInclude(a => a.Patient)
            .Include(c => c.Appointment!).ThenInclude(a => a.Slot)
            .SingleOrDefaultAsync(c => c.AppointmentId == id && userId != null
                && c.Appointment!.Patient!.IdentityUserId == userId);
        if (consultation is null
            || (string.IsNullOrWhiteSpace(consultation.Prescription) && string.IsNullOrWhiteSpace(consultation.TestsAdvised)))
            return NotFound();

        var appointment = consultation.Appointment!;
        var doctor = consultation.Doctor!;

        // Bangla or other letters: show the printable page (Print > Save as PDF) so no medicine name is written wrong.
        if (!PrescriptionPdf.CanWrite(appointment, doctor, consultation))
            return View("~/Views/Doctor/PrintPrescription.cshtml", new DoctorPrescriptionPrintViewModel
            {
                Appointment = appointment,
                Doctor = doctor,
                Consultation = consultation
            });

        var logoPath = Path.Combine(environment.WebRootPath, "images", "comfort-brand.png");
        var logo = System.IO.File.Exists(logoPath) ? await System.IO.File.ReadAllBytesAsync(logoPath) : null;
        var pdf = PrescriptionPdf.Create(appointment, doctor, consultation, logo);

        var disposition = new ContentDispositionHeaderValue(download ? "attachment" : "inline");
        disposition.SetHttpFileName(PrescriptionPdf.FileName(appointment));
        Response.Headers.ContentDisposition = disposition.ToString();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(pdf, PrescriptionPdf.ContentType);
    }

    // FEATURE 15: Who may open a report: reception = all, doctor = own patients, patient = own and family.
    private async Task<bool> CanViewAsync(int patientId, string? patientUserId)
    {
        var userId = _userManager.GetUserId(User);
        if (userId is null) return false;

        // Reception staff manage every patient's records.
        if (User.IsInRole("Receptionist")) return true;

        // A doctor can open reports of patients on their own approved or completed appointments.
        if (User.IsInRole("Doctor")
            && await _context.Appointments.AnyAsync(a => a.PatientId == patientId
                && a.Slot!.Doctor!.IdentityUserId == userId && a.Slot.Doctor.IsActive
                && (a.Status == AppointmentStatuses.Approved || a.Status == AppointmentStatuses.Completed)))
            return true;

        // A patient can open reports for themself and family members on their account.
        return User.IsInRole("Patient") && patientUserId == userId;
    }
}
