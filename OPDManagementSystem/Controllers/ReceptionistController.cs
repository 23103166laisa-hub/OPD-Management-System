using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Controllers;

[Authorize(Roles = "Receptionist")]
public class ReceptionistController : Controller
{
    private readonly OPDContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public ReceptionistController(OPDContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    #region Reception desk (appointments of the day)

    public async Task<IActionResult> Index(string? search, DateOnly? date)
    {
        var selectedDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var start = selectedDate.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        var query = AppointmentQuery().Where(a => a.Slot!.StartsAt >= start && a.Slot.StartsAt < end);
        var term = search?.Trim();
        if (!string.IsNullOrWhiteSpace(term))
        {
            query = query.Where(a => a.Patient!.Name.Contains(term) || a.Patient.Phone.Contains(term));
        }

        var appointments = await query.OrderBy(a => a.Slot!.StartsAt).ThenBy(a => a.AppointmentId).ToListAsync();

        // FEATURE 33: Upcoming appointments - every Booked/Approved visit after the shown date (or after today),
        // so a booking for next week or next month is also seen on the desk. The search works here too.
        var today = DateOnly.FromDateTime(DateTime.Today);
        var upcomingFrom = (selectedDate > today ? selectedDate : today).AddDays(1);
        var upcomingStart = upcomingFrom.ToDateTime(TimeOnly.MinValue);
        var upcomingQuery = AppointmentQuery().Where(a => a.Slot!.StartsAt >= upcomingStart
            && (a.Status == AppointmentStatuses.Booked || a.Status == AppointmentStatuses.Approved));
        if (!string.IsNullOrWhiteSpace(term))
        {
            upcomingQuery = upcomingQuery.Where(a => a.Patient!.Name.Contains(term) || a.Patient.Phone.Contains(term));
        }

        return View(new ReceptionistDashboardViewModel
        {
            SelectedDate = selectedDate,
            SearchTerm = term,
            Appointments = appointments,
            PendingApprovalCount = appointments.Count(a => a.Status == AppointmentStatuses.Booked),
            ApprovedCount = appointments.Count(a => a.Status == AppointmentStatuses.Approved),
            UpcomingFrom = upcomingFrom,
            UpcomingTotal = await upcomingQuery.CountAsync(),
            UpcomingAppointments = await upcomingQuery.OrderBy(a => a.Slot!.StartsAt).ThenBy(a => a.AppointmentId)
                .Take(ReceptionistDashboardViewModel.UpcomingLimit).ToListAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> AppointmentDetails(int id)
    {
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (appointment is null) return NotFound();

        return View(new ReceptionistAppointmentDetailsViewModel
        {
            Appointment = appointment,
            PatientEmail = await GetPatientEmailAsync(appointment.Patient)
        });
    }

    #endregion

    #region Patient profile, report upload and patient edit (FEATURE 14)

    [HttpGet]
    public async Task<IActionResult> PatientProfile(int id)
    {
        var patientRecord = await _context.Patients.SingleOrDefaultAsync(p => p.PatientId == id);
        if (patientRecord is null) return NotFound();
        var appointments = await AppointmentQuery().Where(a => a.PatientId == id)
            .OrderByDescending(a => a.Slot!.StartsAt).ToListAsync();

        return View(new ReceptionistPatientProfileViewModel
        {
            Patient = patientRecord,
            Email = await GetPatientEmailAsync(patientRecord),
            Appointments = appointments,
            Records = await _context.PatientMedicalRecords.Where(r => r.PatientId == id)
                .OrderByDescending(r => r.CreatedAt).ToListAsync()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddRecord(int id, AddMedicalRecordViewModel input)
    {
        if (!await _context.Patients.AnyAsync(p => p.PatientId == id)) return NotFound();

        // FEATURE 14, 38: Reception uploads only lab reports, saved as the printed report PDF. Medicines come from the doctor.
        var reportPdf = await MedicalReportPdf.ReadAsync(input.ReportFile, ModelState, nameof(input.ReportFile));
        if (!ModelState.IsValid || reportPdf is null)
        {
            TempData["ErrorMessage"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(PatientProfile), new { id });
        }

        _context.PatientMedicalRecords.Add(input.ToRecord(id, reportPdf));
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Lab report uploaded. The patient can see it in Lab reports and collect the printed copy from reception.";
        return RedirectToAction(nameof(PatientProfile), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteRecord(int id)
    {
        var record = await _context.PatientMedicalRecords.SingleOrDefaultAsync(r => r.PatientMedicalRecordId == id);
        if (record is null) return NotFound();
        // Reception can delete only the reports it uploads. Prescriptions and medicines belong to the doctor.
        // FEATURE 14: Reception can delete only the reports it uploads.
        if (!MedicalReportPdf.IsReport(record.RecordType))
        {
            TempData["ErrorMessage"] = "Prescriptions and medicines are managed by the doctor and cannot be deleted here.";
            return RedirectToAction(nameof(PatientProfile), new { id = record.PatientId });
        }

        _context.PatientMedicalRecords.Remove(record);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "The record was deleted.";
        return RedirectToAction(nameof(PatientProfile), new { id = record.PatientId });
    }

    [HttpGet]
    public async Task<IActionResult> EditPatient(int id)
    {
        var patientRecord = await _context.Patients.SingleOrDefaultAsync(p => p.PatientId == id);
        if (patientRecord is null) return NotFound();
        return View(await BuildPatientEditModelAsync(patientRecord));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPatient(ReceptionistEditPatientViewModel input)
    {
        var patientRecord = await _context.Patients.SingleOrDefaultAsync(p => p.PatientId == input.PatientId);
        if (patientRecord is null) return NotFound();

        input.Email = await GetPatientEmailAsync(patientRecord);
        if (!ModelState.IsValid) return View(input);

        patientRecord.Name = input.Name.Trim();
        patientRecord.Phone = input.Phone.Trim();
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Patient details updated.";
        return RedirectToAction(nameof(PatientProfile), new { id = patientRecord.PatientId });
    }

    #endregion

    #region Lab reports: give the printed report to the patient (FEATURE 38)

    // status: "ready" = still at the desk, "collected" = given to the patient, "all" = both.
    [HttpGet]
    public async Task<IActionResult> LabReports(string? search, string status = "ready")
    {
        status = status is "collected" or "all" ? status : "ready";
        var term = search?.Trim();
        var reports = _context.PatientMedicalRecords.AsNoTracking()
            .Where(r => r.RecordType == PatientRecordTypes.LabReport);
        var readyCount = await reports.CountAsync(r => r.CollectedAt == null);

        if (status == "ready") reports = reports.Where(r => r.CollectedAt == null);
        if (status == "collected") reports = reports.Where(r => r.CollectedAt != null);
        var patients = new List<patient>();
        if (!string.IsNullOrEmpty(term))
        {
            reports = reports.Where(r => r.Patient!.Name.Contains(term) || r.Patient.Phone.Contains(term) || r.Title.Contains(term));
            // The same search finds the patient for whom a new report is uploaded.
            patients = await _context.Patients.AsNoTracking()
                .Where(p => p.Name.Contains(term) || p.Phone.Contains(term))
                .OrderBy(p => p.Name).Take(10).ToListAsync();
        }

        return View(new ReceptionistLabReportsViewModel
        {
            Status = status,
            SearchTerm = term,
            ReadyCount = readyCount,
            Total = await reports.CountAsync(),
            Reports = await reports.Include(r => r.Patient).OrderByDescending(r => r.CreatedAt)
                .Take(ReceptionistLabReportsViewModel.Limit).ToListAsync(),
            Patients = patients
        });
    }

    // collected = true: the printed report was given to the patient. false: undo a wrong click.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetReportCollected(int id, bool collected, string? returnUrl)
    {
        var report = await _context.PatientMedicalRecords.Include(r => r.Patient)
            .SingleOrDefaultAsync(r => r.PatientMedicalRecordId == id && r.RecordType == PatientRecordTypes.LabReport);
        if (report is null) return NotFound();

        // A second click on an old page must not change the saved date.
        if (collected != report.CollectedAt.HasValue)
        {
            report.CollectedAt = collected ? DateTime.UtcNow : null;
            report.HandedOverBy = collected ? User.Identity!.Name : null;
            await _context.SaveChangesAsync();
        }
        TempData["SuccessMessage"] = collected
            ? $"{report.Title} report given to {report.Patient?.Name}."
            : $"{report.Title} report of {report.Patient?.Name} is ready at reception again.";
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(LabReports));
    }

    #endregion

    #region Walk-in booking (FEATURE 18, FEATURE 01)

    [HttpGet]
    public async Task<IActionResult> BookWalkIn(int? departmentId, int? patientId, DateOnly? date)
    {
        var input = new ReceptionistAppointmentFormViewModel
        {
            PatientId = patientId,
            DepartmentId = departmentId,
            AppointmentDate = date ?? DateOnly.FromDateTime(DateTime.Today)
        };
        return View(await BuildAppointmentFormAsync(input));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BookWalkIn(ReceptionistAppointmentFormViewModel input)
    {
        ValidateAppointmentSelection(input);
        if (input.IsNewPatient)
        {
            ModelState.Remove(nameof(input.PatientId));
            if (string.IsNullOrWhiteSpace(input.NewPatientName))
                ModelState.AddModelError(nameof(input.NewPatientName), "Enter the walk-in patient's name.");
        }
        else
        {
            ModelState.Remove(nameof(input.NewPatientName));
            ModelState.Remove(nameof(input.NewPatientPhone));
            if (input.PatientId is null || !await _context.Patients.AnyAsync(p => p.PatientId == input.PatientId))
                ModelState.AddModelError(nameof(input.PatientId), "Choose an existing patient or select new walk-in patient.");
        }

        if (!ModelState.IsValid) return View(await BuildAppointmentFormAsync(input));

        // FEATURE 01: Prevent double booking - Serializable transaction (same as the patient booking).
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        patient patientRecord;
        if (input.IsNewPatient)
        {
            patientRecord = new patient
            {
                Name = input.NewPatientName.Trim(),
                Phone = input.NewPatientPhone.Trim(),
                Relationship = "Self"
            };
            _context.Patients.Add(patientRecord);
            await _context.SaveChangesAsync();
        }
        else
        {
            patientRecord = await _context.Patients.SingleAsync(p => p.PatientId == input.PatientId);
        }

        var slot = await _context.AppointmentSlots.Include(s => s.Doctor).Include(s => s.Room)
            .SingleOrDefaultAsync(s => s.AppointmentSlotId == input.AppointmentSlotId);
        // FEATURE 01: Refuse the slot if someone has already booked it.
        if (!IsValidAvailableSlot(slot, input.DepartmentId!.Value, input.DoctorId!.Value, input.AppointmentDate!.Value))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "This time was just booked or is no longer available. Choose another time.");
            return View(await BuildAppointmentFormAsync(input));
        }
        // FEATURE 23: Refuse when the doctor already has the admin's daily patient limit for that date.
        if (await DailyPatientLimit.IsFullAsync(_context, slot!.DoctorId, input.AppointmentDate.Value))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, DailyPatientLimit.FullMessage);
            return View(await BuildAppointmentFormAsync(input));
        }

        // FEATURE 01: Mark the slot as booked.
        slot!.IsBooked = true;
        var appointment = new Appointment
        {
            PatientId = patientRecord.PatientId,
            AppointmentSlotId = slot.AppointmentSlotId,
            BookedAt = DateTime.UtcNow,
            Status = AppointmentStatuses.Booked
        };
        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Appointment booked for {patientRecord.Name}. Approve it when the patient arrives.";
        return RedirectToAction(nameof(AppointmentDetails), new { id = appointment.AppointmentId });
    }

    #endregion

    #region Reschedule and cancel (FEATURE 17)

    [HttpGet]
    public async Task<IActionResult> Reschedule(int id)
    {
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (!CanChangeAppointment(appointment)) return NotFound();

        var input = new ReceptionistAppointmentFormViewModel
        {
            AppointmentId = id,
            PatientId = appointment!.PatientId,
            DepartmentId = appointment.Slot!.Doctor?.DepartmentId,
            DoctorId = appointment.Slot.DoctorId,
            AppointmentDate = DateOnly.FromDateTime(appointment.Slot.StartsAt),
            CurrentAppointmentText = FormatAppointment(appointment)
        };
        return View("Reschedule", await BuildAppointmentFormAsync(input));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(int id, ReceptionistAppointmentFormViewModel input)
    {
        input.AppointmentId = id;
        ValidateAppointmentSelection(input);
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (!CanChangeAppointment(appointment)) return NotFound();
        input.PatientId = appointment!.PatientId;
        input.CurrentAppointmentText = FormatAppointment(appointment);
        ModelState.Remove(nameof(input.PatientId));
        ModelState.Remove(nameof(input.IsNewPatient));
        ModelState.Remove(nameof(input.NewPatientName));
        ModelState.Remove(nameof(input.NewPatientPhone));
        if (!ModelState.IsValid) return View("Reschedule", await BuildAppointmentFormAsync(input));

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (!CanChangeAppointment(appointment))
        {
            await transaction.RollbackAsync();
            return NotFound();
        }

        var newSlot = await _context.AppointmentSlots.Include(s => s.Doctor).Include(s => s.Room)
            .SingleOrDefaultAsync(s => s.AppointmentSlotId == input.AppointmentSlotId);
        if (!IsValidAvailableSlot(newSlot, input.DepartmentId!.Value, input.DoctorId!.Value, input.AppointmentDate!.Value)
            || newSlot!.AppointmentSlotId == appointment!.AppointmentSlotId)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "That time is not available. Choose a different available time.");
            return View("Reschedule", await BuildAppointmentFormAsync(input));
        }
        // FEATURE 23: Daily patient limit (this appointment itself is not counted).
        if (await DailyPatientLimit.IsFullAsync(_context, newSlot.DoctorId, input.AppointmentDate.Value, appointment.AppointmentId))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, DailyPatientLimit.FullMessage);
            return View("Reschedule", await BuildAppointmentFormAsync(input));
        }

        var oldSlot = await _context.AppointmentSlots.FindAsync(appointment!.AppointmentSlotId);
        if (oldSlot is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }
        // FEATURE 17: Reschedule frees the old slot and books the new one.
        oldSlot.IsBooked = false;
        newSlot!.IsBooked = true;
        appointment.AppointmentSlotId = newSlot.AppointmentSlotId;
        appointment.Status = AppointmentStatuses.Booked;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "The appointment time was changed.";
        return RedirectToAction(nameof(AppointmentDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (!CanChangeAppointment(appointment))
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Only a future appointment that has not been completed can be cancelled.";
            return RedirectToAction(nameof(Index));
        }

        // FEATURE 17: Cancel frees the slot for other patients.
        appointment!.Status = AppointmentStatuses.Cancelled;
        appointment.Slot!.IsBooked = false;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "The appointment was cancelled and its time is available again.";
        return RedirectToAction(nameof(Index), new { date = DateOnly.FromDateTime(appointment.Slot.StartsAt) });
    }

    #endregion

    #region Availability and booking page data for JavaScript

    [HttpGet]
    public async Task<IActionResult> Availability(int? departmentId, int? doctorId, DateOnly? date)
    {
        var selectedDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var dayStart = selectedDate.ToDateTime(TimeOnly.MinValue);
        var query = _context.AppointmentSlots.Include(s => s.Doctor).ThenInclude(d => d!.Department)
            .Include(s => s.Room)
            .Where(s => s.StartsAt >= dayStart && s.StartsAt < dayStart.AddDays(1) && s.StartsAt > DateTime.Now
                && s.Doctor!.IsActive && s.Room!.IsActive);

        if (departmentId.HasValue) query = query.Where(s => s.Doctor!.DepartmentId == departmentId.Value);
        if (doctorId.HasValue) query = query.Where(s => s.DoctorId == doctorId.Value);

        return View(new ReceptionistAvailabilityViewModel
        {
            SelectedDate = selectedDate,
            DepartmentId = departmentId,
            DoctorId = doctorId,
            Departments = await _context.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync(),
            Doctors = departmentId.HasValue
                ? await _context.Doctors.Where(d => d.IsActive && d.DepartmentId == departmentId).OrderBy(d => d.Name).ToListAsync()
                : await _context.Doctors.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync(),
            Slots = await query.OrderBy(s => s.StartsAt).ToListAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Doctors(int departmentId)
    {
        var doctors = await _context.Doctors.Where(d => d.DepartmentId == departmentId && d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new { id = d.DoctorId, text = d.Name + " - " + d.Specialty })
            .ToListAsync();
        return Json(doctors);
    }

    [HttpGet]
    public async Task<IActionResult> DaySlots(int departmentId, int doctorId, DateOnly date)
    {
        var start = date.ToDateTime(TimeOnly.MinValue);
        var slots = await _context.AppointmentSlots
            .Where(s => s.StartsAt >= start && s.StartsAt < start.AddDays(1) && s.StartsAt > DateTime.Now
                && s.DoctorId == doctorId && s.Doctor!.DepartmentId == departmentId
                && s.Doctor.IsActive && s.Room!.IsActive && s.Room.DepartmentId == departmentId)
            .OrderBy(s => s.StartsAt)
            .Select(s => new { id = s.AppointmentSlotId, s.StartsAt, s.IsBooked })
            .ToListAsync();
        // FEATURE 23: When the doctor's day is full, every time is shown as not available.
        var dayFull = await DailyPatientLimit.IsFullAsync(_context, doctorId, date);
        return Json(slots.Select(s => new { s.id, IsBooked = s.IsBooked || dayFull, text = s.StartsAt.ToString("hh:mm tt") }));
    }

    #endregion

    #region Approve appointment (FEATURE 04)

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (appointment?.Slot?.Doctor?.Department is null || appointment.Status != AppointmentStatuses.Booked)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Only a booked appointment can be approved.";
            DateOnly? appointmentDate = appointment?.Slot is null
                ? null
                : DateOnly.FromDateTime(appointment.Slot.StartsAt);
            return RedirectToAction(nameof(Index), new { date = appointmentDate });
        }

        // FEATURE 31: An online booking is approved only after its 20% advance is verified.
        if (appointment.Advance is not null && appointment.Advance.Status != AdvanceStatuses.Verified)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Check the patient's advance payment first. Verify it, then approve.";
            return RedirectToAction(nameof(AppointmentDetails), new { id });
        }

        // FEATURE 04: Booked -> Approved. After this, the doctor can see the appointment.
        appointment.Status = AppointmentStatuses.Approved;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Appointment approved. {appointment.Patient?.Name} is now visible to {appointment.Slot.Doctor.Name}.";
        return RedirectToAction(nameof(Index), new { date = DateOnly.FromDateTime(appointment.Slot.StartsAt) });
    }

    #endregion

    #region Check the 20% advance (FEATURE 31)

    // Reception finds the TrxID in the hospital's bKash/Nagad account and marks it Verified.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyAdvance(int id)
    {
        // Serializable, so Verify and Reject pressed at the same moment cannot both win.
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var advance = await _context.AdvancePayments.Include(p => p.Appointment)
            .SingleOrDefaultAsync(p => p.AppointmentId == id);
        if (advance?.Appointment is null) return NotFound();
        if (advance.Status != AdvanceStatuses.Pending || advance.Appointment.Status != AppointmentStatuses.Booked)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "This advance has already been checked.";
            return RedirectToAction(nameof(AppointmentDetails), new { id });
        }

        advance.Status = AdvanceStatuses.Verified;
        advance.CheckedBy = User.Identity!.Name;
        advance.CheckedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Advance of {advance.Amount:N0} Tk (TrxID {advance.TransactionId}) verified. You can approve the appointment now.";
        return RedirectToAction(nameof(AppointmentDetails), new { id });
    }

    // FEATURE 35: One click from the desk - the TrxID was found, so the advance is verified and the appointment approved together.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyAndApprove(int id, string? returnUrl)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (appointment?.Advance is null || appointment.Slot?.Doctor is null) return NotFound();
        if (appointment.Advance.Status != AdvanceStatuses.Pending || appointment.Status != AppointmentStatuses.Booked)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "This appointment has already been checked.";
            return DeskRedirect(returnUrl, appointment.Slot.StartsAt);
        }

        appointment.Advance.Status = AdvanceStatuses.Verified;
        appointment.Advance.CheckedBy = User.Identity!.Name;
        appointment.Advance.CheckedAt = DateTime.UtcNow;
        appointment.Status = AppointmentStatuses.Approved;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Advance of {appointment.Advance.Amount:N0} Tk verified and appointment approved. {appointment.Patient?.Name} is now visible to {appointment.Slot.Doctor.Name}.";
        return DeskRedirect(returnUrl, appointment.Slot.StartsAt);
    }

    // Back to the page the button was pressed on (desk with its date/search, or details), only inside this site.
    private IActionResult DeskRedirect(string? returnUrl, DateTime visit) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(Index), new { date = DateOnly.FromDateTime(visit) });

    // The TrxID was not found: the advance is rejected, the appointment is cancelled and its time is free again.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectAdvance(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (appointment?.Advance is null || appointment.Slot is null) return NotFound();
        if (appointment.Advance.Status != AdvanceStatuses.Pending || appointment.Status != AppointmentStatuses.Booked)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "This advance has already been checked.";
            return RedirectToAction(nameof(AppointmentDetails), new { id });
        }

        appointment.Advance.Status = AdvanceStatuses.Rejected;
        appointment.Advance.CheckedBy = User.Identity!.Name;
        appointment.Advance.CheckedAt = DateTime.UtcNow;
        appointment.Status = AppointmentStatuses.Cancelled;
        appointment.Slot.IsBooked = false;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Advance rejected. Appointment #{id} was cancelled and the {appointment.Slot.StartsAt:hh:mm tt} time is free again.";
        return RedirectToAction(nameof(Index), new { date = DateOnly.FromDateTime(appointment.Slot.StartsAt) });
    }

    #endregion

    #region Helpers

    private async Task<ReceptionistAppointmentFormViewModel> BuildAppointmentFormAsync(ReceptionistAppointmentFormViewModel input)
    {
        input.AppointmentDate ??= DateOnly.FromDateTime(DateTime.Today);
        input.ExistingPatients = await _context.Patients.OrderBy(p => p.Name).ToListAsync();
        input.Departments = await _context.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();

        if (input.DepartmentId.HasValue)
        {
            input.Doctors = await _context.Doctors.Where(d => d.IsActive && d.DepartmentId == input.DepartmentId)
                .OrderBy(d => d.Name).ToListAsync();
        }
        if (input.DepartmentId.HasValue && input.DoctorId.HasValue && input.AppointmentDate.HasValue)
        {
            var start = input.AppointmentDate.Value.ToDateTime(TimeOnly.MinValue);
            input.DaySlots = await _context.AppointmentSlots
                .Where(s => s.StartsAt >= start && s.StartsAt < start.AddDays(1) && s.StartsAt > DateTime.Now
                    && s.DoctorId == input.DoctorId && s.Doctor!.DepartmentId == input.DepartmentId
                    && s.Doctor.IsActive && s.Room!.IsActive && s.Room.DepartmentId == input.DepartmentId)
                .AsNoTracking().OrderBy(s => s.StartsAt).ToListAsync();
            // FEATURE 23: A full day shows every time as not available.
            if (await DailyPatientLimit.IsFullAsync(_context, input.DoctorId.Value, input.AppointmentDate.Value, input.AppointmentId))
                input.DaySlots.ForEach(s => s.IsBooked = true);
        }
        return input;
    }

    private void ValidateAppointmentSelection(ReceptionistAppointmentFormViewModel input)
    {
        if (input.DepartmentId is null) ModelState.AddModelError(nameof(input.DepartmentId), "Choose a department.");
        if (input.DoctorId is null) ModelState.AddModelError(nameof(input.DoctorId), "Choose a doctor.");
        if (input.AppointmentDate is null) ModelState.AddModelError(nameof(input.AppointmentDate), "Choose an appointment date.");
        if (input.AppointmentSlotId is null) ModelState.AddModelError(nameof(input.AppointmentSlotId), "Choose an available time.");
        if (input.AppointmentDate.HasValue
            && (input.AppointmentDate.Value < DateOnly.FromDateTime(DateTime.Today)
                || input.AppointmentDate.Value > DateOnly.FromDateTime(DateTime.Today.AddDays(30))))
        {
            ModelState.AddModelError(nameof(input.AppointmentDate), "Choose a date within the next 30 days.");
        }
    }

    // FEATURE 01: Main check - the slot must exist, must not be booked, must be in the future and must match the chosen department, doctor and date.
    private static bool IsValidAvailableSlot(AppointmentSlot? slot, int departmentId, int doctorId, DateOnly date) =>
        slot is not null && !slot.IsBooked && slot.StartsAt > DateTime.Now
        && DateOnly.FromDateTime(slot.StartsAt) == date
        && slot.DoctorId == doctorId && slot.Doctor?.DepartmentId == departmentId
        && slot.Room?.DepartmentId == departmentId && slot.Doctor.IsActive && slot.Room.IsActive;

    private static bool CanChangeAppointment(Appointment? appointment) =>
        appointment?.Slot is not null
        && (appointment.Status == AppointmentStatuses.Booked || appointment.Status == AppointmentStatuses.Approved)
        && appointment.Slot.StartsAt > DateTime.Now;

    private IQueryable<Appointment> AppointmentQuery() => _context.Appointments
        .Include(a => a.Patient)
        .Include(a => a.Advance)
        .Include(a => a.Slot!).ThenInclude(s => s!.Doctor!).ThenInclude(d => d!.Department)
        .Include(a => a.Slot!).ThenInclude(s => s!.Room);

    private async Task<string?> GetPatientEmailAsync(patient? patientRecord)
    {
        if (string.IsNullOrWhiteSpace(patientRecord?.IdentityUserId)) return null;
        return (await _userManager.FindByIdAsync(patientRecord.IdentityUserId))?.Email;
    }

    private async Task<ReceptionistEditPatientViewModel> BuildPatientEditModelAsync(patient patientRecord) => new()
    {
        PatientId = patientRecord.PatientId,
        Name = patientRecord.Name,
        Phone = patientRecord.Phone,
        Email = await GetPatientEmailAsync(patientRecord)
    };

    private static string FormatAppointment(Appointment appointment) =>
        $"{appointment.Patient?.Name} · {appointment.Slot?.Doctor?.Department?.Name} · {appointment.Slot?.Doctor?.Name} · {appointment.Slot?.StartsAt:ddd, dd MMM yyyy, hh:mm tt}";

    #endregion
}
