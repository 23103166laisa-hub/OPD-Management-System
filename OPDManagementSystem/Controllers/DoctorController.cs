using System.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Controllers;

[Authorize(Roles = "Doctor")]
public class DoctorController : Controller
{
    private readonly OPDContext _context;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly SignInManager<IdentityUser> _signInManager;
    private readonly IWebHostEnvironment _environment;

    public DoctorController(
        OPDContext context,
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager,
        IWebHostEnvironment environment)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
        _environment = environment;
    }

    #region Doctor login and account setup (FEATURE 12)

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("Doctor"))
        {
            return RedirectToAction(nameof(Index));
        }

        return View(new DoctorLoginViewModel
        {
            ReturnUrl = returnUrl,
            AllowRegistration = _environment.IsDevelopment()
        });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(DoctorLoginViewModel input)
    {
        input.AllowRegistration = _environment.IsDevelopment();
        if (!ModelState.IsValid) return View(input);

        var email = (input.Email ?? string.Empty).Trim();
        var user = await _userManager.FindByEmailAsync(email);
        // FEATURE 12: Only an account that has the Doctor role and is linked to an active doctor profile can sign in.
        var linkedDoctorExists = user is not null
            && await _context.Doctors.AnyAsync(d => d.IdentityUserId == user.Id && d.IsActive);
        if (user is null || !linkedDoctorExists || !await _userManager.IsInRoleAsync(user, "Doctor"))
        {
            ModelState.AddModelError(string.Empty, "Doctor sign-in failed. If this is the first sign-in for this doctor profile, choose Create doctor account below and set its email and password first.");
            return View(input);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user, input.Password, input.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            return !string.IsNullOrWhiteSpace(input.ReturnUrl) && Url.IsLocalUrl(input.ReturnUrl)
                ? LocalRedirect(input.ReturnUrl)
                : RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "This account is temporarily locked. Please try again later."
            : "Doctor email or password is incorrect.");
        return View(input);
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Register()
    {
        if (!_environment.IsDevelopment()) return NotFound();
        return View(await BuildDoctorRegistrationModelAsync(new DoctorRegistrationViewModel()));
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(DoctorRegistrationViewModel input)
    {
        if (!_environment.IsDevelopment()) return NotFound();

        var email = (input.Email ?? string.Empty).Trim();
        var doctor = input.DoctorId.HasValue
            ? await _context.Doctors.SingleOrDefaultAsync(d => d.DoctorId == input.DoctorId.Value && d.IsActive)
            : null;
        if (doctor is null)
        {
            ModelState.AddModelError(nameof(input.DoctorId), "Choose an active doctor profile.");
        }
        else if (doctor.IdentityUserId is not null)
        {
            ModelState.AddModelError(nameof(input.DoctorId), "This doctor profile already has a login.");
        }

        input.Email = email;
        if (ModelState.IsValid && await _userManager.FindByEmailAsync(email) is not null)
        {
            ModelState.AddModelError(nameof(input.Email), "An account already uses this email. Enter a different email.");
        }

        if (!ModelState.IsValid)
        {
            return View(await BuildDoctorRegistrationModelAsync(input));
        }

        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var createResult = await _userManager.CreateAsync(user, input.Password);
        if (!createResult.Succeeded)
        {
            await transaction.RollbackAsync();
            foreach (var error in createResult.Errors)
            {
                ModelState.AddModelError(nameof(input.Password), error.Description);
            }
            return View(await BuildDoctorRegistrationModelAsync(input));
        }

        var roleResult = await _userManager.AddToRoleAsync(user, "Doctor");
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();
            foreach (var error in roleResult.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(await BuildDoctorRegistrationModelAsync(input));
        }

        doctor!.IdentityUserId = user.Id;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "Doctor account created. Sign in with your email and password.";
        return RedirectToAction(nameof(Login));
    }

    #endregion

    #region Doctor desk and consultation history (FEATURE 05)

    // FEATURE 05: The doctor sees only their own appointments that reception has Approved.
    // FEATURE 34: The top list is one day (today by default). Below it, every later appointment of this doctor
    // is shown as "Upcoming appointments", and the patient search works on both lists.
    public async Task<IActionResult> Index(DateOnly? date, string? search)
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return View("ProfileNotAssigned");

        var term = search?.Trim();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var shownDate = date ?? today;

        // The whole day stays visible, even when a visit time has passed.
        var dayStart = shownDate.ToDateTime(TimeOnly.MinValue);
        var appointmentsQuery = AppointmentQuery()
            .Where(a => a.Slot!.DoctorId == doctor.DoctorId
                && a.Status == AppointmentStatuses.Approved
                && a.Slot.StartsAt >= dayStart && a.Slot.StartsAt < dayStart.AddDays(1));

        // FEATURE 34: Upcoming = this doctor's Booked and Approved visits after the shown day (next days, next month...).
        // Booked ones are shown so the doctor knows about them; they open only after reception approves them.
        var upcomingFrom = (shownDate > today ? shownDate : today).AddDays(1);
        var upcomingStart = upcomingFrom.ToDateTime(TimeOnly.MinValue);
        var upcomingQuery = AppointmentQuery()
            .Where(a => a.Slot!.DoctorId == doctor.DoctorId && a.Slot.StartsAt >= upcomingStart
                && (a.Status == AppointmentStatuses.Booked || a.Status == AppointmentStatuses.Approved));

        // FEATURE 34: Search by patient name or phone.
        if (!string.IsNullOrWhiteSpace(term))
        {
            appointmentsQuery = appointmentsQuery.Where(a => a.Patient!.Name.Contains(term) || a.Patient.Phone.Contains(term));
            upcomingQuery = upcomingQuery.Where(a => a.Patient!.Name.Contains(term) || a.Patient.Phone.Contains(term));
        }

        return View(new DoctorDashboardViewModel
        {
            Doctor = doctor,
            SelectedDate = date,
            ShownDate = shownDate,
            SearchTerm = term,
            Appointments = await appointmentsQuery.OrderBy(a => a.Slot!.StartsAt).ToListAsync(),
            UpcomingFrom = upcomingFrom,
            UpcomingTotal = await upcomingQuery.CountAsync(),
            UpcomingAppointments = await upcomingQuery.OrderBy(a => a.Slot!.StartsAt).ThenBy(a => a.AppointmentId)
                .Take(DoctorDashboardViewModel.UpcomingLimit).ToListAsync()
        });
    }

    public async Task<IActionResult> History()
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return View("ProfileNotAssigned");

        var consultations = await _context.DoctorConsultations
            .Where(c => c.DoctorId == doctor.DoctorId)
            .Include(c => c.Appointment!).ThenInclude(a => a.Patient)
            .Include(c => c.Appointment!).ThenInclude(a => a.Slot!).ThenInclude(s => s!.Doctor!).ThenInclude(d => d!.Department)
            .OrderByDescending(c => c.UpdatedAt)
            .ToListAsync();

        return View(new DoctorHistoryViewModel { Doctor = doctor, Consultations = consultations });
    }

    #endregion

    #region Consultation, prescription and tests advised (FEATURE 06, FEATURE 07)

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return View("ProfileNotAssigned");

        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a =>
            a.AppointmentId == id && a.Slot!.DoctorId == doctor.DoctorId
                && (a.Status == AppointmentStatuses.Approved || a.Status == AppointmentStatuses.Completed));
        if (appointment is null) return NotFound();

        var consultation = await _context.DoctorConsultations
            .SingleOrDefaultAsync(c => c.AppointmentId == id && c.DoctorId == doctor.DoctorId);

        return View(new DoctorAppointmentDetailsViewModel
        {
            Appointment = appointment,
            Doctor = doctor,
            ChiefComplaint = consultation?.ChiefComplaint ?? string.Empty,
            Diagnosis = consultation?.Diagnosis ?? string.Empty,
            ConsultationNotes = consultation?.ConsultationNotes ?? string.Empty,
            Prescription = consultation?.Prescription ?? string.Empty,
            TestsAdvised = consultation?.TestsAdvised ?? string.Empty,
            FollowUpInstructions = consultation?.FollowUpInstructions ?? string.Empty,
            HasConsultation = consultation is not null,
            CanConsult = ConsultationOpen(appointment),
            PatientRecords = await PatientRecordsAsync(appointment.PatientId)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveConsultation(int id, DoctorAppointmentDetailsViewModel input)
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return Forbid();

        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a =>
            a.AppointmentId == id && a.Slot!.DoctorId == doctor.DoctorId
                && (a.Status == AppointmentStatuses.Approved || a.Status == AppointmentStatuses.Completed));
        if (appointment is null) return NotFound();
        // FEATURE 36: No consultation, prescription or tests before the appointment day.
        if (!ConsultationOpen(appointment))
        {
            TempData["ErrorMessage"] = $"Consultation opens on the appointment day ({appointment.Slot!.StartsAt:dd MMM yyyy}). Nothing was saved.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var consultation = await _context.DoctorConsultations
            .SingleOrDefaultAsync(c => c.AppointmentId == id && c.DoctorId == doctor.DoctorId);
        if (!ModelState.IsValid)
        {
            input.Appointment = appointment;
            input.Doctor = doctor;
            input.HasConsultation = consultation is not null;
            input.PatientRecords = await PatientRecordsAsync(appointment.PatientId);
            return View("Details", input);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        consultation ??= new DoctorConsultation
        {
            AppointmentId = appointment.AppointmentId,
            DoctorId = doctor.DoctorId,
            CreatedAt = DateTime.UtcNow
        };
        consultation.ChiefComplaint = input.ChiefComplaint.Trim();
        consultation.Diagnosis = input.Diagnosis.Trim();
        consultation.ConsultationNotes = input.ConsultationNotes.Trim();
        consultation.Prescription = (input.Prescription ?? string.Empty).Trim();
        consultation.TestsAdvised = (input.TestsAdvised ?? string.Empty).Trim();
        consultation.FollowUpInstructions = (input.FollowUpInstructions ?? string.Empty).Trim();
        consultation.UpdatedAt = DateTime.UtcNow;

        if (_context.Entry(consultation).State == EntityState.Detached)
        {
            _context.DoctorConsultations.Add(consultation);
        }

        // FEATURE 06: Saving the consultation marks the appointment Completed.
        appointment.Status = AppointmentStatuses.Completed;

        // The prescription and the advised tests also go to the patient's Medical records.
        await SyncConsultationRecordAsync(appointment, PatientRecordTypes.Prescription,
            $"Prescription for appointment #{appointment.AppointmentId}", consultation.Prescription);
        await SyncConsultationRecordAsync(appointment, PatientRecordTypes.TestsAdvised,
            $"Tests advised for appointment #{appointment.AppointmentId}", consultation.TestsAdvised);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = "Consultation saved and the appointment marked complete.";
        return RedirectToAction(nameof(Details), new { id });
    }

    #endregion

    #region Print prescription (FEATURE 08)

    [HttpGet]
    public async Task<IActionResult> PrintPrescription(int id)
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return Forbid();

        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a =>
            a.AppointmentId == id && a.Slot!.DoctorId == doctor.DoctorId
                && (a.Status == AppointmentStatuses.Approved || a.Status == AppointmentStatuses.Completed));
        if (appointment is null) return NotFound();

        var consultation = await _context.DoctorConsultations
            .SingleOrDefaultAsync(c => c.AppointmentId == id && c.DoctorId == doctor.DoctorId);
        if (consultation is null
            || (string.IsNullOrWhiteSpace(consultation.Prescription) && string.IsNullOrWhiteSpace(consultation.TestsAdvised)))
            return NotFound();

        return View(new DoctorPrescriptionPrintViewModel
        {
            Appointment = appointment,
            Doctor = doctor,
            Consultation = consultation
        });
    }

    #endregion

    #region My slots: the doctor adds own appointment times (FEATURE 40)

    // FEATURE 40: The doctor sees the times of one day and can add a time of their own choice.
    [HttpGet]
    public async Task<IActionResult> Slots(DateOnly? date)
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return View("ProfileNotAssigned");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var shownDate = date ?? today;
        var dayStart = shownDate.ToDateTime(TimeOnly.MinValue);
        var slots = await _context.AppointmentSlots
            .Where(s => s.DoctorId == doctor.DoctorId && s.StartsAt >= dayStart && s.StartsAt < dayStart.AddDays(1))
            .OrderBy(s => s.StartsAt)
            .ToListAsync();
        var slotIds = slots.Select(s => s.AppointmentSlotId).ToList();
        var usedSlotIds = await _context.Appointments
            .Where(a => slotIds.Contains(a.AppointmentSlotId))
            .Select(a => a.AppointmentSlotId).Distinct().ToListAsync();

        return View(new DoctorSlotsViewModel
        {
            Doctor = doctor,
            Date = shownDate,
            MinDate = today,
            MaxDate = LastSlotDay(),
            PatientCount = await DailyPatientLimit.CountAsync(_context, doctor.DoctorId, shownDate),
            Slots = slots.Select(s => new DoctorSlotRow
            {
                Slot = s,
                AddedByDoctor = !IsSystemTime(doctor, s.StartsAt),
                CanRemove = !IsSystemTime(doctor, s.StartsAt) && !s.IsBooked
                    && !usedSlotIds.Contains(s.AppointmentSlotId) && s.StartsAt > DateTime.Now
            }).ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSlot(DateOnly date, TimeOnly? time)
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return Forbid();

        var today = DateOnly.FromDateTime(DateTime.Today);
        if (time is null)
        {
            TempData["ErrorMessage"] = "Choose a time for the new slot.";
            return RedirectToAction(nameof(Slots), new { date });
        }
        if (date < today || date > LastSlotDay())
        {
            TempData["ErrorMessage"] = $"Slots can be added from today up to {LastSlotDay():dd MMM yyyy}.";
            return RedirectToAction(nameof(Slots), new { date });
        }

        // Seconds are dropped so 12:00 is always saved as 12:00:00.
        var startsAt = date.ToDateTime(new TimeOnly(time.Value.Hour, time.Value.Minute));
        var endsAt = startsAt.AddMinutes(SlotGenerator.SlotMinutes);
        if (startsAt <= DateTime.Now)
        {
            TempData["ErrorMessage"] = "This time has already passed. Choose a later time.";
            return RedirectToAction(nameof(Slots), new { date });
        }
        if (endsAt.Date != startsAt.Date)
        {
            TempData["ErrorMessage"] = $"A slot is {SlotGenerator.SlotMinutes} minutes and must end on the same day. Choose an earlier time.";
            return RedirectToAction(nameof(Slots), new { date });
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        // FEATURE 40: Two times of the same doctor may not overlap (each slot is 20 minutes).
        var overlapping = await _context.AppointmentSlots.AnyAsync(s => s.DoctorId == doctor.DoctorId
            && s.StartsAt < endsAt && s.EndsAt > startsAt);
        if (overlapping)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = $"You already have a slot that overlaps {startsAt:hh:mm tt}. Each slot is {SlotGenerator.SlotMinutes} minutes; choose a time at least {SlotGenerator.SlotMinutes} minutes away.";
            return RedirectToAction(nameof(Slots), new { date });
        }

        // The same department room that the system uses for this doctor's normal times.
        var room = await _context.Rooms.Where(r => r.DepartmentId == doctor.DepartmentId && r.IsActive)
            .OrderBy(r => r.RoomId).FirstOrDefaultAsync();
        if (room is null)
        {
            room = new Room { Name = $"Schedule {doctor.DepartmentId:00}", DepartmentId = doctor.DepartmentId };
            _context.Rooms.Add(room);
            await _context.SaveChangesAsync();
        }

        _context.AppointmentSlots.Add(new AppointmentSlot
        {
            DoctorId = doctor.DoctorId,
            RoomId = room.RoomId,
            StartsAt = startsAt,
            EndsAt = endsAt
        });

        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "This slot could not be saved because the same time already exists. Refresh and try again.";
            return RedirectToAction(nameof(Slots), new { date });
        }

        var bookedToday = await DailyPatientLimit.CountAsync(_context, doctor.DoctorId, date);
        TempData["SuccessMessage"] = bookedToday >= doctor.DailyPatientLimit
            ? $"Slot {startsAt:hh:mm tt} added for {date:dd MMM yyyy}. Note: this day already has {bookedToday} patient(s) and your daily limit is {doctor.DailyPatientLimit}, so patients cannot book it until the admin raises the limit."
            : $"Slot {startsAt:hh:mm tt} added for {date:dd MMM yyyy}. Patients and reception can now book it.";
        return RedirectToAction(nameof(Slots), new { date });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveSlot(int id)
    {
        var doctor = await CurrentDoctorAsync();
        if (doctor is null) return Forbid();

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var slot = await _context.AppointmentSlots
            .SingleOrDefaultAsync(s => s.AppointmentSlotId == id && s.DoctorId == doctor.DoctorId);
        if (slot is null) return NotFound();

        var date = DateOnly.FromDateTime(slot.StartsAt);
        // FEATURE 40: Only a time the doctor added, not yet started and never used by an appointment, can be removed.
        // The hospital's normal times are made again by the system, so they are not removed here.
        string? problem = IsSystemTime(doctor, slot.StartsAt)
            ? "This is one of the hospital's normal OPD times, so it cannot be removed here. Ask the admin to change your daily limit instead."
            : slot.StartsAt <= DateTime.Now
                ? "This time has already started or passed."
                : slot.IsBooked || await _context.Appointments.AnyAsync(a => a.AppointmentSlotId == slot.AppointmentSlotId)
                    ? "An appointment uses this time, so it cannot be removed. Ask reception to reschedule or cancel it first."
                    : null;
        if (problem is not null)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = problem;
            return RedirectToAction(nameof(Slots), new { date });
        }

        _context.AppointmentSlots.Remove(slot);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = $"Slot {slot.StartsAt:hh:mm tt} on {date:dd MMM yyyy} removed.";
        return RedirectToAction(nameof(Slots), new { date });
    }

    // FEATURE 40: Doctors add times in the same booking window as the system (today + 30 days).
    private static DateOnly LastSlotDay() =>
        DateOnly.FromDateTime(DateTime.Today.AddDays(SlotGenerator.DaysAhead - 1));

    // true = the system makes this time for the doctor every day (FEATURE 02, FEATURE 23), so it would come back after removal.
    private static bool IsSystemTime(Doctor doctor, DateTime startsAt) =>
        SlotGenerator.Times.Take(Math.Clamp(doctor.DailyPatientLimit, 1, SlotGenerator.MaxDailyLimit))
            .Contains(startsAt.TimeOfDay);

    #endregion

    #region Helpers

    private Task<Doctor?> CurrentDoctorAsync()
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId)) return Task.FromResult<Doctor?>(null);

        return _context.Doctors.Include(d => d.Department)
            .SingleOrDefaultAsync(d => d.IdentityUserId == userId && d.IsActive);
    }

    // Keeps one record of this type per appointment: creates or updates it, or removes it when the text is empty.
    // FEATURE 07: Copies the prescription and the tests advised into the patient's Medical records.
    private async Task SyncConsultationRecordAsync(Appointment appointment, string recordType, string title, string text)
    {
        var record = await _context.PatientMedicalRecords.SingleOrDefaultAsync(r =>
            r.AppointmentId == appointment.AppointmentId && r.RecordType == recordType);
        if (string.IsNullOrWhiteSpace(text))
        {
            if (record is not null) _context.PatientMedicalRecords.Remove(record);
            return;
        }

        if (record is null)
        {
            record = new PatientMedicalRecord
            {
                PatientId = appointment.PatientId,
                AppointmentId = appointment.AppointmentId,
                RecordType = recordType
            };
            _context.PatientMedicalRecords.Add(record);
        }
        record.Title = title;
        record.Summary = text;
        record.CreatedAt = DateTime.UtcNow;
    }

    private Task<List<PatientMedicalRecord>> PatientRecordsAsync(int patientId) =>
        _context.PatientMedicalRecords.Where(r => r.PatientId == patientId)
            .OrderByDescending(r => r.CreatedAt).ToListAsync();

    private async Task<DoctorRegistrationViewModel> BuildDoctorRegistrationModelAsync(DoctorRegistrationViewModel input)
    {
        input.AvailableDoctors = await _context.Doctors
            .Include(d => d.Department)
            .Where(d => d.IsActive && d.IdentityUserId == null)
            .OrderBy(d => d.Name)
            .ToListAsync();
        return input;
    }

    // FEATURE 36: The doctor can consult from the appointment day (today or an earlier day), never before it.
    private static bool ConsultationOpen(Appointment appointment) =>
        appointment.Slot is not null && DateOnly.FromDateTime(appointment.Slot.StartsAt) <= DateOnly.FromDateTime(DateTime.Today);

    private IQueryable<Appointment> AppointmentQuery() => _context.Appointments
        .Include(a => a.Patient)
        .Include(a => a.Slot!).ThenInclude(s => s!.Doctor!).ThenInclude(d => d!.Department)
        .Include(a => a.Slot!).ThenInclude(s => s!.Room);

    #endregion
}
