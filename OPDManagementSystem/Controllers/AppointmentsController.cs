using System.Data;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Controllers;

[Authorize(Roles = "Patient")]
public class AppointmentsController : Controller
{
    private readonly OPDContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public AppointmentsController(OPDContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    #region Patient: my appointments list

    public async Task<IActionResult> Index()
    {
        var patientIds = await OwnedPatients().Select(p => p.PatientId).ToArrayAsync();
        if (patientIds.Length == 0) return RedirectToAction("Profile", "Patient");

        var appointments = await AppointmentQuery()
            .Where(a => patientIds.Contains(a.PatientId))
            .OrderBy(a => a.Slot!.StartsAt < DateTime.Now)
            .ThenBy(a => a.Slot!.StartsAt)
            .ToListAsync();
        return View(appointments);
    }

    #endregion

    #region Book an appointment (FEATURE 01)

    [HttpGet]
    public async Task<IActionResult> Book(int? departmentId)
    {
        if (!await OwnedPatients().AnyAsync()) return RedirectToAction("Profile", "Patient");
        return View(await BuildFormAsync(new AppointmentFormViewModel
        {
            DepartmentId = departmentId,
            AppointmentDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(AppointmentFormViewModel input)
    {
        if (input.PatientId is null || input.DepartmentId is null || input.DoctorId is null
            || input.AppointmentDate is null || input.AppointmentSlotId is null)
        {
            ModelState.AddModelError(string.Empty, "Choose the patient, department, doctor, date, and an available time.");
            return View(await BuildFormAsync(input));
        }

        var patient = await OwnedPatients().SingleOrDefaultAsync(p => p.PatientId == input.PatientId.Value);
        if (patient is null)
        {
            ModelState.AddModelError(nameof(input.PatientId), "Choose yourself or a family member from your account.");
            return View(await BuildFormAsync(input));
        }

        // FEATURE 30: Check the 20% advance details before holding the slot.
        var method = AdvancePolicy.Methods.FirstOrDefault(m => string.Equals(m, input.PaymentMethod, StringComparison.OrdinalIgnoreCase));
        var senderNumber = input.SenderNumber?.Trim().Replace(" ", "").Replace("-", "") ?? "";
        var transactionId = input.TransactionId?.Trim().ToUpperInvariant() ?? "";
        if (method is null)
            ModelState.AddModelError(nameof(input.PaymentMethod), "Choose bKash or Nagad.");
        if (!Regex.IsMatch(senderNumber, "^01[3-9][0-9]{8}$"))
            ModelState.AddModelError(nameof(input.SenderNumber), "Enter the 11-digit mobile number you sent the money from (for example 017XXXXXXXX).");
        if (!Regex.IsMatch(transactionId, "^[A-Z0-9]{8,20}$"))
            ModelState.AddModelError(nameof(input.TransactionId), "Enter the Transaction ID (TrxID) from the bKash/Nagad message: 8 to 20 letters and numbers.");
        else if (await _context.AdvancePayments.AnyAsync(p => p.TransactionId == transactionId))
            ModelState.AddModelError(nameof(input.TransactionId), "This Transaction ID has already been used for another appointment.");
        if (!ModelState.IsValid) return View(await BuildFormAsync(input));

        // FEATURE 01: Prevent double booking - this Serializable transaction locks the slot, so two people cannot book the same time at the same moment.
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var slot = await _context.AppointmentSlots.Include(s => s.Doctor).Include(s => s.Room)
            .SingleOrDefaultAsync(s => s.AppointmentSlotId == input.AppointmentSlotId.Value);
        // FEATURE 01: Refuse the slot if someone has already booked it.
        if (!IsValidAvailableSlot(slot, input.DepartmentId.Value, input.DoctorId.Value, input.AppointmentDate.Value))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "That time is no longer available. Please choose another time.");
            return View(await BuildFormAsync(input));
        }
        // FEATURE 23: Refuse when the doctor already has the admin's daily patient limit for that date.
        if (await DailyPatientLimit.IsFullAsync(_context, slot!.DoctorId, input.AppointmentDate.Value))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, DailyPatientLimit.FullMessage);
            return View(await BuildFormAsync(input));
        }

        // FEATURE 01: Mark the slot as booked, so nobody else can take it.
        slot!.IsBooked = true;
        // FEATURE 30: The appointment and its 20% advance are saved together.
        var advance = new AdvancePayment
        {
            ConsultationFee = slot.Doctor!.ConsultationFee,
            Amount = AdvancePolicy.AmountFor(slot.Doctor.ConsultationFee),
            Method = method!,
            SenderNumber = senderNumber,
            TransactionId = transactionId,
            Status = AdvanceStatuses.Pending,
            SubmittedAt = DateTime.UtcNow
        };
        _context.Appointments.Add(new Appointment
        {
            PatientId = patient.PatientId,
            AppointmentSlotId = slot.AppointmentSlotId,
            BookedAt = DateTime.UtcNow,
            Status = AppointmentStatuses.Booked,
            Advance = advance
        });
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // FEATURE 30: Someone saved the same TrxID at the same moment; the unique index keeps only the first.
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            if (!await _context.AdvancePayments.AnyAsync(p => p.TransactionId == transactionId)) throw;
            ModelState.AddModelError(nameof(input.TransactionId), "This Transaction ID has already been used for another appointment.");
            return View(await BuildFormAsync(input));
        }
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Appointment booked for {patient.Name}. Reception will check your {advance.Amount:N0} Tk {advance.Method} advance (TrxID {advance.TransactionId}) and then approve the appointment.";
        return RedirectToAction(nameof(Index));
    }

    #endregion

    #region Reschedule and cancel (FEATURE 17)

    [HttpGet]
    public async Task<IActionResult> Reschedule(int id)
    {
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id
            && OwnedPatients().Any(p => p.PatientId == a.PatientId));
        if (appointment?.Slot is null || !CanPatientChangeAppointment(appointment))
            return NotFound();

        var input = new AppointmentFormViewModel
        {
            RescheduleAppointmentId = appointment.AppointmentId,
            CurrentAppointmentText = FormatAppointment(appointment),
            PatientId = appointment.PatientId,
            DepartmentId = appointment.Slot.Doctor?.DepartmentId,
            DoctorId = appointment.Slot.DoctorId,
            AppointmentDate = DateOnly.FromDateTime(appointment.Slot.StartsAt)
        };
        return View("Book", await BuildFormAsync(input));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(int id, AppointmentFormViewModel input)
    {
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id
            && OwnedPatients().Any(p => p.PatientId == a.PatientId));
        if (appointment?.Slot is null || !CanPatientChangeAppointment(appointment))
            return NotFound();

        input.RescheduleAppointmentId = id;
        input.CurrentAppointmentText = FormatAppointment(appointment);
        input.PatientId = appointment.PatientId;
        if (input.DepartmentId is null || input.DoctorId is null || input.AppointmentDate is null || input.AppointmentSlotId is null)
        {
            ModelState.AddModelError(string.Empty, "Choose a department, doctor, date, and a new available time.");
            return View("Book", await BuildFormAsync(input));
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var newSlot = await _context.AppointmentSlots.Include(s => s.Doctor).Include(s => s.Room)
            .SingleOrDefaultAsync(s => s.AppointmentSlotId == input.AppointmentSlotId.Value);
        if (!IsValidAvailableSlot(newSlot, input.DepartmentId.Value, input.DoctorId.Value, input.AppointmentDate.Value)
            || newSlot!.AppointmentSlotId == appointment.AppointmentSlotId)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "That time is unavailable. Please choose another time.");
            return View("Book", await BuildFormAsync(input));
        }
        // FEATURE 23: Daily patient limit (this appointment itself is not counted).
        if (await DailyPatientLimit.IsFullAsync(_context, newSlot.DoctorId, input.AppointmentDate.Value, appointment.AppointmentId))
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, DailyPatientLimit.FullMessage);
            return View("Book", await BuildFormAsync(input));
        }

        var oldSlot = await _context.AppointmentSlots.FindAsync(appointment.AppointmentSlotId);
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
        TempData["SuccessMessage"] = "Your appointment has been rescheduled.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id
            && OwnedPatients().Any(p => p.PatientId == a.PatientId));
        if (appointment?.Slot is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }
        if (!CanPatientChangeAppointment(appointment))
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Only future appointments that are not completed can be cancelled.";
            return RedirectToAction(nameof(Index));
        }

        // FEATURE 17: Cancel frees the slot for other patients.
        // FEATURE 30: The advance is not refunded; it stays with the doctor.
        appointment.Status = AppointmentStatuses.Cancelled;
        appointment.Slot.IsBooked = false;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = appointment.Advance?.Status == AdvanceStatuses.Verified
            ? $"Your appointment has been cancelled. The {appointment.Advance.Amount:N0} Tk advance is not refunded."
            : "Your appointment has been cancelled.";
        return RedirectToAction(nameof(Index));
    }

    #endregion

    #region Booking page data for JavaScript (doctor list, time slots)

    [HttpGet]
    public async Task<IActionResult> Doctors(int departmentId)
    {
        var doctors = await _context.Doctors.Where(d => d.DepartmentId == departmentId && d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new { id = d.DoctorId, text = d.Name + " — " + d.Specialty, fee = d.ConsultationFee })
            .ToListAsync();
        // FEATURE 30: The page shows the fee and the 20% advance of the chosen doctor.
        return Json(doctors.Select(d => new { d.id, d.text, fee = d.fee.ToString("0"), advance = AdvancePolicy.AmountFor(d.fee).ToString("0") }));
    }

    [HttpGet]
    // FEATURE 01: Sends IsBooked for each time, so the page shows booked times in red and disables them.
    public async Task<IActionResult> DaySlots(int departmentId, int doctorId, DateOnly date)
    {
        var start = date.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        var slots = await _context.AppointmentSlots
            .Where(s => s.StartsAt >= start && s.StartsAt < end && s.StartsAt > DateTime.Now
                && s.DoctorId == doctorId && s.Doctor!.DepartmentId == departmentId
                && s.Doctor.IsActive && s.Room!.IsActive && s.Room.DepartmentId == departmentId)
            .OrderBy(s => s.StartsAt)
            .Select(s => new { id = s.AppointmentSlotId, s.StartsAt, s.IsBooked })
            .ToListAsync();
        // FEATURE 23: When the doctor's day is full, every time is shown as not available.
        var dayFull = await DailyPatientLimit.IsFullAsync(_context, doctorId, date);
        return Json(slots.Select(s => new
        {
            s.id,
            IsBooked = s.IsBooked || dayFull,
            text = s.StartsAt.ToString("hh:mm tt")
        }));
    }

    #endregion

    #region Helpers

    // FEATURE 09: A patient can use only their own and their family members' records.
    private IQueryable<patient> OwnedPatients() => _context.Patients.Where(p => p.IdentityUserId == _userManager.GetUserId(User));

    private static bool CanPatientChangeAppointment(Appointment appointment) =>
        (appointment.Status == AppointmentStatuses.Booked || appointment.Status == AppointmentStatuses.Approved)
        && appointment.Slot is not null
        && appointment.Slot.StartsAt > DateTime.Now;

    private IQueryable<Appointment> AppointmentQuery() => _context.Appointments
        .Include(a => a.Patient)
        .Include(a => a.Advance)
        .Include(a => a.Slot!).ThenInclude(s => s.Doctor!).ThenInclude(d => d.Department)
        .Include(a => a.Slot!).ThenInclude(s => s.Room);

    private async Task<AppointmentFormViewModel> BuildFormAsync(AppointmentFormViewModel input)
    {
        var userId = _userManager.GetUserId(User)!;
        input.AppointmentDate ??= DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        input.FamilyMembers = await OwnedPatients().OrderBy(p => p.Relationship == "Self" ? 0 : 1).ThenBy(p => p.Name).ToListAsync();
        input.PatientId ??= input.FamilyMembers.FirstOrDefault(p => p.Relationship == "Self")?.PatientId
            ?? input.FamilyMembers.FirstOrDefault()?.PatientId;
        input.Departments = await _context.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();

        if (input.DepartmentId.HasValue)
        {
            input.Doctors = await _context.Doctors.Where(d => d.DepartmentId == input.DepartmentId && d.IsActive)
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
            if (await DailyPatientLimit.IsFullAsync(_context, input.DoctorId.Value, input.AppointmentDate.Value, input.RescheduleAppointmentId))
                input.DaySlots.ForEach(s => s.IsBooked = true);
        }
        return input;
    }

    // FEATURE 01: Main check - the slot must exist, must not be booked, must be in the future and must match the chosen department, doctor and date.
    private static bool IsValidAvailableSlot(AppointmentSlot? slot, int departmentId, int doctorId, DateOnly date) =>
        slot is not null && !slot.IsBooked && slot.StartsAt > DateTime.Now
        && DateOnly.FromDateTime(slot.StartsAt) == date
        && slot.DoctorId == doctorId && slot.Doctor?.DepartmentId == departmentId
        && slot.Room?.DepartmentId == departmentId && slot.Doctor.IsActive && slot.Room.IsActive;

    private static string FormatAppointment(Appointment appointment) =>
        $"{appointment.Slot?.StartsAt:ddd, dd MMM yyyy · hh:mm tt} · {appointment.Slot?.Doctor?.Name}";

    #endregion
}
