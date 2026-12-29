using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Controllers;

[Authorize(Roles = "Patient")]
public class PatientController : Controller
{
    private readonly OPDContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public PatientController(OPDContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    #region Patient dashboard

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var family = await OwnedPatients(userId).OrderBy(p => p.Relationship == "Self" ? 0 : 1).ThenBy(p => p.Name).ToListAsync();
        var self = family.FirstOrDefault(p => p.Relationship == "Self") ?? family.FirstOrDefault();
        if (self is null) return RedirectToAction(nameof(Profile));

        var patientIds = family.Select(p => p.PatientId).ToArray();
        var upcoming = await AppointmentQuery()
            .Where(a => patientIds.Contains(a.PatientId)
                && (a.Status == AppointmentStatuses.Booked || a.Status == AppointmentStatuses.Approved)
                && a.Slot!.StartsAt >= DateTime.Now)
            .OrderBy(a => a.Slot!.StartsAt)
            .Take(5)
            .ToListAsync();

        return View(new PatientDashboardViewModel
        {
            PatientName = self.Name,
            UpcomingAppointmentCount = upcoming.Count,
            UpcomingAppointments = upcoming,
            FamilyMembers = family,
            PrescriptionCount = await CountRecords(patientIds, PatientRecordTypes.Prescription),
            ReportCount = await CountRecords(patientIds, PatientRecordTypes.LabReport),
            MedicineCount = (await MedicineListAsync(patientIds)).Count
        });
    }

    #endregion

    #region My profile

    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userId = _userManager.GetUserId(User)!;
        var user = await _userManager.GetUserAsync(User);
        var patient = await OwnedPatients(userId).OrderBy(p => p.Relationship == "Self" ? 0 : 1).FirstOrDefaultAsync();
        return View(new PatientProfileViewModel
        {
            PatientId = patient?.PatientId,
            Name = patient?.Name ?? string.Empty,
            Phone = patient?.Phone ?? user?.PhoneNumber ?? string.Empty,
            Email = user?.Email
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(PatientProfileViewModel input)
    {
        var userId = _userManager.GetUserId(User)!;
        var user = await _userManager.GetUserAsync(User);
        input.Email = user?.Email;
        if (!ModelState.IsValid) return View(input);

        var patient = await OwnedPatients(userId).OrderBy(p => p.Relationship == "Self" ? 0 : 1).FirstOrDefaultAsync();
        if (patient is null)
        {
            patient = new patient { IdentityUserId = userId, Relationship = "Self" };
            _context.Patients.Add(patient);
        }
        patient.Name = input.Name.Trim();
        patient.Phone = input.Phone.Trim();
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Your profile has been saved.";
        return RedirectToAction(nameof(Profile));
    }

    #endregion

    #region Family members

    [HttpGet]
    public async Task<IActionResult> FamilyMembers()
    {
        var userId = _userManager.GetUserId(User)!;
        return View(new PatientFamilyViewModel { Members = await OwnedPatients(userId).OrderBy(p => p.Relationship == "Self" ? 0 : 1).ThenBy(p => p.Name).ToListAsync() });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddFamilyMember(PatientFamilyViewModel input)
    {
        var allowedRelationships = new[] { "Son", "Daughter", "Wife", "Husband", "Father", "Mother", "Other" };
        if (!allowedRelationships.Contains(input.NewMember.Relationship, StringComparer.Ordinal))
            ModelState.AddModelError("NewMember.Relationship", "Choose a relationship from the list.");

        if (!ModelState.IsValid)
        {
            var userId = _userManager.GetUserId(User)!;
            input.Members = await OwnedPatients(userId).OrderBy(p => p.Relationship == "Self" ? 0 : 1).ThenBy(p => p.Name).ToListAsync();
            return View("FamilyMembers", input);
        }

        _context.Patients.Add(new patient
        {
            Name = input.NewMember.Name.Trim(),
            Phone = input.NewMember.Phone.Trim(),
            Relationship = input.NewMember.Relationship,
            IdentityUserId = _userManager.GetUserId(User)
        });
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Family member added. You can now book an appointment for them.";
        return RedirectToAction(nameof(FamilyMembers));
    }

    #endregion

    #region Medical records: prescriptions, reports, medicines

    [HttpGet]
    public async Task<IActionResult> Records(string section = "prescriptions")
    {
        var typeFilter = section.ToLowerInvariant() switch
        {
            // FEATURE 38: The patient sees only lab reports here.
            "reports" => new[] { PatientRecordTypes.LabReport },
            "medicines" => new[] { PatientRecordTypes.Medicine },
            // Advised tests come from the same consultation, so they are shown with the prescriptions.
            _ => new[] { PatientRecordTypes.Prescription, PatientRecordTypes.TestsAdvised }
        };
        section = section.ToLowerInvariant() is "reports" or "medicines" ? section.ToLowerInvariant() : "prescriptions";
        var ids = await OwnedPatients(_userManager.GetUserId(User)!).Select(p => p.PatientId).ToArrayAsync();
        var records = section == "medicines"
            ? await MedicineListAsync(ids)
            : await _context.PatientMedicalRecords.Include(r => r.Patient)
                .Where(r => ids.Contains(r.PatientId) && typeFilter.Contains(r.RecordType))
                .OrderByDescending(r => r.CreatedAt).ToListAsync();

        // FEATURE 37: Each doctor visit is one prescription card with a PDF, instead of the typed text.
        var prescriptions = new List<PatientPrescriptionCard>();
        if (section == "prescriptions")
        {
            prescriptions = await _context.DoctorConsultations
                .Where(c => ids.Contains(c.Appointment!.PatientId) && (c.Prescription != "" || c.TestsAdvised != ""))
                .OrderByDescending(c => c.Appointment!.Slot!.StartsAt)
                .Select(c => new PatientPrescriptionCard
                {
                    AppointmentId = c.AppointmentId,
                    PatientName = c.Appointment!.Patient!.Name,
                    DoctorName = c.Doctor!.Name,
                    DepartmentName = c.Doctor.Department!.Name,
                    VisitDate = c.Appointment.Slot!.StartsAt,
                    Medicines = c.Prescription,
                    Tests = c.TestsAdvised
                }).ToListAsync();
            // Records that already have a PDF card are not listed a second time.
            var withPdf = prescriptions.Select(p => p.AppointmentId).ToHashSet();
            records = records.Where(r => r.AppointmentId is not int visitId || !withPdf.Contains(visitId)).ToList();
        }

        return View(new PatientRecordsViewModel
        {
            Section = section,
            Prescriptions = prescriptions,
            Records = records,
            FamilyMembers = await OwnedPatients(_userManager.GetUserId(User)!).OrderBy(p => p.Name).ToListAsync()
        });
    }

    #endregion

    #region My doctors and departments

    [HttpGet]
    public async Task<IActionResult> MyDoctors()
    {
        var ids = await OwnedPatients(_userManager.GetUserId(User)!).Select(p => p.PatientId).ToArrayAsync();
        var visits = await _context.Appointments
            .Where(a => ids.Contains(a.PatientId))
            .Select(a => new
            {
                a.Slot!.DoctorId,
                DoctorName = a.Slot.Doctor!.Name,
                a.Slot.Doctor.Specialty,
                DepartmentName = a.Slot.Doctor.Department!.Name,
                AppointmentDate = a.Slot.StartsAt
            }).ToListAsync();
        var doctors = visits.GroupBy(v => v.DoctorId).Select(group => new PatientDoctorVisit
        {
            DoctorId = group.Key,
            DoctorName = group.First().DoctorName,
            Specialty = group.First().Specialty,
            DepartmentName = group.First().DepartmentName,
            LastAppointment = group.Max(v => v.AppointmentDate)
        }).OrderBy(d => d.DoctorName).ToList();
        return View(new PatientDoctorsViewModel { Doctors = doctors });
    }

    [HttpGet]
    public async Task<IActionResult> Departments()
    {
        var departments = await _context.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        return View(departments);
    }

    #endregion

    #region Helpers

    // FEATURE 09: A patient can see only their own and their family members' records.
    private IQueryable<patient> OwnedPatients(string userId) => _context.Patients.Where(p => p.IdentityUserId == userId);

    // "My medicines" shows each medicine line from the doctors' prescriptions (one line = one medicine),
    // plus any medicine records that were added separately in the past. Nothing extra is stored.
    // FEATURE 16: "My medicines" is built from the lines of the doctor's prescriptions.
    private async Task<List<PatientMedicalRecord>> MedicineListAsync(int[] patientIds)
    {
        var records = await _context.PatientMedicalRecords.AsNoTracking().Include(r => r.Patient)
            .Where(r => patientIds.Contains(r.PatientId)
                && (r.RecordType == PatientRecordTypes.Prescription || r.RecordType == PatientRecordTypes.Medicine))
            .ToListAsync();

        var appointmentIds = records.Where(r => r.AppointmentId != null).Select(r => r.AppointmentId!.Value).ToArray();
        var doctorNames = await _context.Appointments
            .Where(a => appointmentIds.Contains(a.AppointmentId))
            .Select(a => new { a.AppointmentId, DoctorName = a.Slot!.Doctor!.Name })
            .ToDictionaryAsync(a => a.AppointmentId, a => a.DoctorName);

        var medicines = new List<PatientMedicalRecord>();
        foreach (var record in records)
        {
            if (record.RecordType == PatientRecordTypes.Medicine)
            {
                medicines.Add(record);
                continue;
            }

            var source = record.AppointmentId is int id && doctorNames.TryGetValue(id, out var doctorName)
                ? $"Prescribed by {doctorName}"
                : "From a prescription";
            foreach (var line in (record.Summary ?? string.Empty).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0))
            {
                medicines.Add(new PatientMedicalRecord
                {
                    PatientMedicalRecordId = record.PatientMedicalRecordId,
                    PatientId = record.PatientId,
                    Patient = record.Patient,
                    RecordType = PatientRecordTypes.Medicine,
                    Title = line,
                    Summary = source,
                    CreatedAt = record.CreatedAt
                });
            }
        }
        return medicines.OrderByDescending(m => m.CreatedAt).ToList();
    }

    private async Task<int> CountRecords(int[] patientIds, string type) =>
        await _context.PatientMedicalRecords.CountAsync(r => patientIds.Contains(r.PatientId) && r.RecordType == type);

    private IQueryable<Appointment> AppointmentQuery() => _context.Appointments
        .Include(a => a.Patient)
        .Include(a => a.Slot!).ThenInclude(s => s.Doctor!).ThenInclude(d => d.Department)
        .Include(a => a.Slot!).ThenInclude(s => s.Room);

    #endregion
}
