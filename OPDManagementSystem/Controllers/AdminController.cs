using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Controllers;

// FEATURE 20-28: Admin module (hospital head). Sees the whole OPD and manages doctors, staff and daily limits.
// Only an account with the Administrator role can open these pages.
[Authorize(Roles = "Administrator")]
public class AdminController : Controller
{
    // Staff roles the admin can create here. Doctors are added from the Doctors page.
    private static readonly string[] StaffRoles = ["Receptionist", "BillingStaff"];

    private readonly OPDContext _context;
    private readonly UserManager<IdentityUser> _userManager;

    public AdminController(OPDContext context, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    #region Dashboard (FEATURE 20)

    public async Task<IActionResult> Index()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var start = DateTime.Today;
        var end = start.AddDays(1);
        var todayAppointments = await _context.Appointments
            .Where(a => a.Slot!.StartsAt >= start && a.Slot.StartsAt < end)
            .Select(a => new { a.Status, a.Slot!.Doctor!.DepartmentId })
            .ToListAsync();
        // Bills are saved in UTC, so the local day is converted first.
        var billStart = start.ToUniversalTime();
        var billEnd = end.ToUniversalTime();
        var todayBills = await _context.Bills.Where(b => b.PaidAt >= billStart && b.PaidAt < billEnd)
            .Select(b => b.Amount).ToListAsync();
        var activeDoctors = await _context.Doctors.Where(d => d.IsActive)
            .Select(d => new { d.DepartmentId, d.DailyPatientLimit }).ToListAsync();

        var departments = await _context.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        var model = new AdminDashboardViewModel
        {
            Today = today,
            TodayTotal = todayAppointments.Count(a => a.Status != AppointmentStatuses.Cancelled),
            TodayBooked = todayAppointments.Count(a => a.Status == AppointmentStatuses.Booked),
            TodayApproved = todayAppointments.Count(a => a.Status == AppointmentStatuses.Approved),
            TodayCompleted = todayAppointments.Count(a => a.Status == AppointmentStatuses.Completed),
            TodayCancelled = todayAppointments.Count(a => a.Status == AppointmentStatuses.Cancelled),
            TodaySlots = await _context.AppointmentSlots.CountAsync(s => s.StartsAt >= start && s.StartsAt < end && s.Doctor!.IsActive),
            TodaySlotsBooked = await _context.AppointmentSlots.CountAsync(s => s.StartsAt >= start && s.StartsAt < end && s.Doctor!.IsActive && s.IsBooked),
            TodayDailyLimitTotal = activeDoctors.Sum(d => d.DailyPatientLimit),
            TodayCollection = todayBills.Sum(),
            TodayBills = todayBills.Count,
            WaitingForPayment = await _context.Appointments.CountAsync(a => a.Status == AppointmentStatuses.Completed && a.Bill == null),
            PatientCount = await _context.Patients.CountAsync(),
            DoctorCount = await _context.Doctors.CountAsync(),
            ActiveDoctorCount = activeDoctors.Count,
            ReceptionistCount = (await _userManager.GetUsersInRoleAsync("Receptionist")).Count,
            BillingStaffCount = (await _userManager.GetUsersInRoleAsync("BillingStaff")).Count,
            Departments = departments.Select(d => new AdminDepartmentTodayRow
            {
                Name = d.Name,
                ActiveDoctors = activeDoctors.Count(x => x.DepartmentId == d.DepartmentId),
                Appointments = todayAppointments.Count(a => a.DepartmentId == d.DepartmentId && a.Status != AppointmentStatuses.Cancelled),
                Completed = todayAppointments.Count(a => a.DepartmentId == d.DepartmentId && a.Status == AppointmentStatuses.Completed)
            }).ToList()
        };
        return View(model);
    }

    #endregion

    #region Appointments and cancel (FEATURE 21)

    // show = "day": one date (today by default), earliest time first.
    // show = "all": every appointment of every date, newest date first, 50 on a page (FEATURE 21).
    // A search (patient name or phone) always looks in all dates.
    public async Task<IActionResult> Appointments(DateOnly? date, int? departmentId, string? status, string? search, string? show, int page = 1)
    {
        var term = search?.Trim();
        var allDates = show == "all" || !string.IsNullOrWhiteSpace(term);
        var query = AppointmentQuery();
        if (!allDates)
        {
            date ??= DateOnly.FromDateTime(DateTime.Today);
            var start = date.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.Slot!.StartsAt >= start && a.Slot.StartsAt < start.AddDays(1));
        }
        else
        {
            date = null;
            if (!string.IsNullOrWhiteSpace(term))
                query = query.Where(a => a.Patient!.Name.Contains(term) || a.Patient.Phone.Contains(term));
        }
        if (departmentId.HasValue) query = query.Where(a => a.Slot!.Doctor!.DepartmentId == departmentId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(a => a.Status == status);

        var total = await query.CountAsync();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)AdminAppointmentsViewModel.PageSize));
        page = Math.Clamp(page, 1, pages);
        var ordered = allDates
            ? query.OrderByDescending(a => a.Slot!.StartsAt).ThenByDescending(a => a.AppointmentId)
            : query.OrderBy(a => a.Slot!.StartsAt).ThenBy(a => a.AppointmentId);

        return View(new AdminAppointmentsViewModel
        {
            AllDates = allDates,
            Date = date,
            DepartmentId = departmentId,
            Status = status,
            Search = term,
            Total = total,
            Page = page,
            Pages = pages,
            Departments = await _context.Departments.OrderBy(d => d.Name).ToListAsync(),
            Appointments = await ordered.Skip((page - 1) * AdminAppointmentsViewModel.PageSize).Take(AdminAppointmentsViewModel.PageSize).ToListAsync()
        });
    }

    // The admin can cancel any Booked or Approved appointment (also a past no-show). The time becomes free again.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? returnUrl)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var appointment = await AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id);
        if (appointment?.Slot is null)
        {
            await transaction.RollbackAsync();
            return NotFound();
        }
        if (appointment.Status != AppointmentStatuses.Booked && appointment.Status != AppointmentStatuses.Approved)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Only a Booked or Approved appointment can be cancelled. A completed visit stays for billing and records.";
            return BackTo(returnUrl);
        }

        appointment.Status = AppointmentStatuses.Cancelled;
        appointment.Slot.IsBooked = false;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"Appointment #{id} of {appointment.Patient?.Name} was cancelled. The {appointment.Slot.StartsAt:hh:mm tt} time is free again.";
        return BackTo(returnUrl);
    }

    #endregion

    #region Slots of a day (FEATURE 22)

    // Every doctor's times for one date: which are booked, by whom, and how full the day is.
    public async Task<IActionResult> Slots(DateOnly? date, int? departmentId)
    {
        var selectedDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        var start = selectedDate.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);

        var slots = await _context.AppointmentSlots.AsNoTracking()
            .Where(s => s.StartsAt >= start && s.StartsAt < end)
            .Where(s => departmentId == null || s.Doctor!.DepartmentId == departmentId)
            .ToListAsync();
        var appointments = await _context.Appointments.AsNoTracking().Include(a => a.Patient)
            .Where(a => a.Slot!.StartsAt >= start && a.Slot.StartsAt < end && a.Status != AppointmentStatuses.Cancelled)
            .ToListAsync();
        var doctorIds = slots.Select(s => s.DoctorId).Distinct().ToList();
        var doctors = await _context.Doctors.AsNoTracking().Include(d => d.Department)
            .Where(d => (d.IsActive || doctorIds.Contains(d.DoctorId))
                && (departmentId == null || d.DepartmentId == departmentId))
            .OrderBy(d => d.Department!.Name).ThenBy(d => d.Name)
            .ToListAsync();

        var rows = doctors.Select(d =>
        {
            var doctorSlots = slots.Where(s => s.DoctorId == d.DoctorId).OrderBy(s => s.StartsAt).ToList();
            return new AdminDoctorDayRow
            {
                Doctor = d,
                PatientCount = appointments.Count(a => doctorSlots.Any(s => s.AppointmentSlotId == a.AppointmentSlotId)),
                Slots = doctorSlots.Select(s => new AdminSlotCell
                {
                    StartsAt = s.StartsAt,
                    Appointment = appointments.FirstOrDefault(a => a.AppointmentSlotId == s.AppointmentSlotId)
                }).ToList()
            };
        }).ToList();

        return View(new AdminSlotsViewModel
        {
            SelectedDate = selectedDate,
            DepartmentId = departmentId,
            Departments = await _context.Departments.OrderBy(d => d.Name).ToListAsync(),
            Doctors = rows
        });
    }

    #endregion

    #region Daily patient limit (FEATURE 23)

    public async Task<IActionResult> DailyLimits(int? departmentId)
    {
        return View(new AdminDailyLimitsViewModel
        {
            DepartmentId = departmentId,
            Departments = await _context.Departments.OrderBy(d => d.Name).ToListAsync(),
            Doctors = await _context.Doctors.Include(d => d.Department)
                .Where(d => departmentId == null || d.DepartmentId == departmentId)
                .OrderBy(d => d.Department!.Name).ThenBy(d => d.Name).ToListAsync()
        });
    }

    // Sets how many patients one doctor can see per day. Pass departmentId with all=true to set every doctor of that department.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetDailyLimit(int? id, int? departmentId, int limit, bool all = false)
    {
        if (limit < 1 || limit > SlotGenerator.MaxDailyLimit)
        {
            TempData["ErrorMessage"] = $"The daily patient limit must be between 1 and {SlotGenerator.MaxDailyLimit}.";
            return RedirectToAction(nameof(DailyLimits), new { departmentId });
        }

        var doctors = all
            ? await _context.Doctors.Where(d => departmentId == null || d.DepartmentId == departmentId).ToListAsync()
            : await _context.Doctors.Where(d => d.DoctorId == id).ToListAsync();
        if (doctors.Count == 0) return NotFound();

        foreach (var doctor in doctors) doctor.DailyPatientLimit = limit;
        await _context.SaveChangesAsync();
        // A higher limit needs more times in the next 31 days. A lower limit is enforced when booking.
        foreach (var doctor in doctors.Where(d => d.IsActive))
            await SlotGenerator.EnsureSlotsAsync(_context, doctor.DoctorId);

        TempData["SuccessMessage"] = doctors.Count == 1
            ? $"{doctors[0].Name} can now see {limit} patients per day."
            : $"{doctors.Count} doctors can now see {limit} patients per day.";
        return RedirectToAction(nameof(DailyLimits), new { departmentId });
    }

    #endregion

    #region Doctor fees (FEATURE 29)

    // Each doctor's consultation fee. The patient pays 20% of it when booking online.
    public async Task<IActionResult> Fees(int? departmentId)
    {
        return View(new AdminDailyLimitsViewModel
        {
            DepartmentId = departmentId,
            Departments = await _context.Departments.OrderBy(d => d.Name).ToListAsync(),
            Doctors = await _context.Doctors.Include(d => d.Department)
                .Where(d => departmentId == null || d.DepartmentId == departmentId)
                .OrderBy(d => d.Department!.Name).ThenBy(d => d.Name).ToListAsync()
        });
    }

    // A new fee is used for new bookings. Advances already paid keep the fee of their booking time.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetFee(int id, int? departmentId, decimal fee)
    {
        if (fee < 100 || fee > 100000)
        {
            TempData["ErrorMessage"] = "The consultation fee must be between 100 and 100,000 Tk.";
            return RedirectToAction(nameof(Fees), new { departmentId });
        }
        var doctor = await _context.Doctors.FindAsync(id);
        if (doctor is null) return NotFound();

        doctor.ConsultationFee = decimal.Round(fee, 0);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"{doctor.Name}'s fee is now {doctor.ConsultationFee:N0} Tk. Advance when booking online: {AdvancePolicy.AmountFor(doctor.ConsultationFee):N0} Tk ({AdvancePolicy.Percent}%).";
        return RedirectToAction(nameof(Fees), new { departmentId });
    }

    #endregion

    #region Doctors and departments (FEATURE 24)

    public async Task<IActionResult> Doctors(int? departmentId)
    {
        var departments = await _context.Departments
            .Include(d => d.Doctors.OrderBy(x => x.Name))
            .OrderBy(d => d.Name).ToListAsync();
        var userIds = departments.SelectMany(d => d.Doctors).Where(d => d.IdentityUserId != null)
            .Select(d => d.IdentityUserId!).ToList();
        var now = DateTime.Now;
        return View(new AdminDoctorsViewModel
        {
            DepartmentId = departmentId,
            Departments = departments,
            Shown = departments.Where(d => departmentId == null || d.DepartmentId == departmentId).ToList(),
            LoginEmails = await _context.Users.Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.Email ?? u.UserName ?? ""),
            UpcomingCounts = await _context.Appointments
                .Where(a => a.Slot!.StartsAt > now
                    && (a.Status == AppointmentStatuses.Booked || a.Status == AppointmentStatuses.Approved))
                .GroupBy(a => a.Slot!.DoctorId)
                .ToDictionaryAsync(g => g.Key, g => g.Count())
        });
    }

    [HttpGet]
    public async Task<IActionResult> AddDoctor(int? departmentId) =>
        View("DoctorForm", await WithDepartmentsAsync(new AdminDoctorFormViewModel { DepartmentId = departmentId }));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDoctor(AdminDoctorFormViewModel input)
    {
        input.Name = input.Name?.Trim() ?? "";
        input.Specialty = input.Specialty?.Trim() ?? "";
        input.Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        if (input.DepartmentId.HasValue && !await _context.Departments.AnyAsync(d => d.DepartmentId == input.DepartmentId))
            ModelState.AddModelError(nameof(input.DepartmentId), "Choose a department from the list.");
        if (await _context.Doctors.AnyAsync(d => d.Name == input.Name))
            ModelState.AddModelError(nameof(input.Name), "A doctor with this name already exists.");
        // The login is optional, but email and password must be given together.
        if ((input.Email is null) != string.IsNullOrEmpty(input.Password))
            ModelState.AddModelError(nameof(input.Email), "To create the login now, enter both email and password. Otherwise leave both empty.");
        if (input.Email is not null && await _userManager.FindByEmailAsync(input.Email) is not null)
            ModelState.AddModelError(nameof(input.Email), "An account already uses this email.");
        if (!ModelState.IsValid) return View("DoctorForm", await WithDepartmentsAsync(input));

        await using var transaction = await _context.Database.BeginTransactionAsync();
        var doctor = new Doctor
        {
            Name = input.Name,
            Specialty = input.Specialty,
            DepartmentId = input.DepartmentId!.Value,
            DailyPatientLimit = input.DailyPatientLimit,
            // FEATURE 29: Fee is set when the doctor is added.
            ConsultationFee = decimal.Round(input.ConsultationFee, 0)
        };
        if (input.Email is not null)
        {
            var user = await CreateAccountAsync(input.Email, input.Password!, "Doctor", nameof(input.Password));
            if (user is null)
            {
                await transaction.RollbackAsync();
                return View("DoctorForm", await WithDepartmentsAsync(input));
            }
            doctor.IdentityUserId = user.Id;
        }
        _context.Doctors.Add(doctor);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        // The new doctor gets appointment times for the next 31 days, so patients can book at once.
        var added = await SlotGenerator.EnsureSlotsAsync(_context, doctor.DoctorId);
        TempData["SuccessMessage"] = $"{doctor.Name} was added with {added} appointment times."
            + (input.Email is null ? " The doctor can create the login later from the Doctor sign-in page." : " The doctor can sign in on the Doctor sign-in page.");
        return RedirectToAction(nameof(Doctors), new { departmentId = doctor.DepartmentId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDepartment(string? name)
    {
        name = name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
        {
            TempData["ErrorMessage"] = "Enter a department name (up to 100 characters).";
            return RedirectToAction(nameof(Doctors));
        }
        if (await _context.Departments.AnyAsync(d => d.Name == name))
        {
            TempData["ErrorMessage"] = "This department already exists.";
            return RedirectToAction(nameof(Doctors));
        }

        var department = new Department { Name = name, Description = $"{name} outpatient consultation" };
        _context.Departments.Add(department);
        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = $"{name} department was added. Now add its doctor.";
        return RedirectToAction(nameof(AddDoctor), new { departmentId = department.DepartmentId });
    }

    #endregion

    #region Staff: receptionists and billing staff (FEATURE 25)

    public async Task<IActionResult> Staff(string role = "Receptionist")
    {
        if (!StaffRoles.Contains(role)) return NotFound();
        var users = await _userManager.GetUsersInRoleAsync(role);
        return View(new AdminStaffViewModel
        {
            Role = role,
            Staff = users.OrderBy(u => u.Email).Select(u => new AdminStaffRow
            {
                Id = u.Id,
                Email = u.Email ?? u.UserName ?? "",
                IsDisabled = IsDisabled(u)
            }).ToList()
        });
    }

    [HttpGet]
    public IActionResult AddStaff(string role)
    {
        if (!StaffRoles.Contains(role)) return NotFound();
        return AccountForm(new AdminAccountFormViewModel { Role = role }, $"Add {RoleTitle(role)}");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStaff(AdminAccountFormViewModel input)
    {
        if (input.Role is null || !StaffRoles.Contains(input.Role)) return NotFound();
        input.Email = input.Email?.Trim() ?? "";
        if (ModelState.IsValid && await _userManager.FindByEmailAsync(input.Email) is not null)
            ModelState.AddModelError(nameof(input.Email), "An account already uses this email.");
        if (!ModelState.IsValid) return AccountForm(input, $"Add {RoleTitle(input.Role)}");

        await using var transaction = await _context.Database.BeginTransactionAsync();
        if (await CreateAccountAsync(input.Email, input.Password, input.Role, nameof(input.Password)) is null)
        {
            await transaction.RollbackAsync();
            return AccountForm(input, $"Add {RoleTitle(input.Role)}");
        }
        await transaction.CommitAsync();
        TempData["SuccessMessage"] = $"{input.Email} was added as {RoleTitle(input.Role)}. They sign in on the normal sign-in page.";
        return RedirectToAction(nameof(Staff), new { role = input.Role });
    }

    // Disable = the account cannot sign in any more (kept for history). Enable = can sign in again.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStaff(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        var role = user is null ? null : await StaffRoleOfAsync(user);
        if (user is null || role is null) return NotFound();

        if (IsDisabled(user))
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            TempData["SuccessMessage"] = $"{user.Email} can sign in again.";
        }
        else
        {
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            // Signs the account out of open sessions at the next security check.
            await _userManager.UpdateSecurityStampAsync(user);
            TempData["SuccessMessage"] = $"{user.Email} is disabled and cannot sign in.";
        }
        return RedirectToAction(nameof(Staff), new { role });
    }

    // The admin sets a new password when a receptionist or billing staff member forgets theirs.
    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null || await StaffRoleOfAsync(user) is null) return NotFound();
        return AccountForm(new AdminAccountFormViewModel { UserId = id, Email = user.Email ?? "" }, $"New password for {user.Email}");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id, AdminAccountFormViewModel input)
    {
        var user = await _userManager.FindByIdAsync(id);
        var role = user is null ? null : await StaffRoleOfAsync(user);
        if (user is null || role is null) return NotFound();
        input.UserId = id;
        input.Email = user.Email ?? "";
        ModelState.Remove(nameof(input.Email));
        if (!ModelState.IsValid) return AccountForm(input, $"New password for {user.Email}");

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, input.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(nameof(input.Password), error.Description);
            return AccountForm(input, $"New password for {user.Email}");
        }
        TempData["SuccessMessage"] = $"New password saved for {user.Email}.";
        return RedirectToAction(nameof(Staff), new { role });
    }

    #endregion

    #region Patients (FEATURE 26)

    public async Task<IActionResult> Patients(string? search)
    {
        var term = search?.Trim();
        var query = _context.Patients.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(term))
            query = query.Where(p => p.Name.Contains(term) || p.Phone.Contains(term));
        var patients = await query.OrderBy(p => p.Name).Take(500).ToListAsync();
        var ids = patients.Select(p => p.PatientId).ToList();
        var userIds = patients.Where(p => p.IdentityUserId != null).Select(p => p.IdentityUserId!).Distinct().ToList();
        var emails = await _context.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email);
        var visits = await _context.Appointments.Where(a => ids.Contains(a.PatientId))
            .Select(a => new { a.PatientId, a.Status, a.Slot!.StartsAt }).ToListAsync();
        var now = DateTime.Now;

        return View(new AdminPatientsViewModel
        {
            Search = term,
            Patients = patients.Select(p => new AdminPatientRow
            {
                Patient = p,
                AccountEmail = p.IdentityUserId is null ? null : emails.GetValueOrDefault(p.IdentityUserId),
                TotalVisits = visits.Count(v => v.PatientId == p.PatientId && v.Status != AppointmentStatuses.Cancelled),
                CompletedVisits = visits.Count(v => v.PatientId == p.PatientId && v.Status == AppointmentStatuses.Completed),
                NextVisit = visits.Where(v => v.PatientId == p.PatientId && v.StartsAt > now
                        && (v.Status == AppointmentStatuses.Booked || v.Status == AppointmentStatuses.Approved))
                    .Select(v => (DateTime?)v.StartsAt).Min()
            }).ToList()
        });
    }

    #endregion

    #region Collections report (FEATURE 27)

    // Money received by billing staff between two dates, in total and per doctor.
    public async Task<IActionResult> Collections(DateOnly? from, DateOnly? to)
    {
        var toDate = to ?? DateOnly.FromDateTime(DateTime.Today);
        var fromDate = from ?? toDate.AddDays(-6);
        if (fromDate > toDate) (fromDate, toDate) = (toDate, fromDate);
        return View(await LoadCollectionsAsync(fromDate, toDate));
    }

    // All money received in these days. The Collections page and the revenue report (FEATURE 39) both use this,
    // so their totals are always the same.
    private async Task<AdminCollectionsViewModel> LoadCollectionsAsync(DateOnly fromDate, DateOnly toDate)
    {
        // PaidAt is stored in UTC, so the local days are converted before comparing.
        var start = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
        var end = toDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).AddDays(1).ToUniversalTime();
        var bills = await _context.Bills.AsNoTracking()
            .Include(b => b.Appointment!).ThenInclude(a => a.Patient)
            .Include(b => b.Appointment!).ThenInclude(a => a.Slot!).ThenInclude(s => s.Doctor!).ThenInclude(d => d.Department)
            .Where(b => b.PaidAt >= start && b.PaidAt < end)
            .OrderByDescending(b => b.PaidAt).ToListAsync();
        // FEATURE 32: Verified advances count as received on the day reception verified them.
        var advances = await _context.AdvancePayments.AsNoTracking()
            .Include(p => p.Appointment!).ThenInclude(a => a.Patient)
            .Include(p => p.Appointment!).ThenInclude(a => a.Slot!).ThenInclude(s => s.Doctor!).ThenInclude(d => d.Department)
            .Where(p => p.Status == AdvanceStatuses.Verified && p.CheckedAt >= start && p.CheckedAt < end)
            .OrderByDescending(p => p.CheckedAt).ToListAsync();

        // Money per doctor = bills + advances. Grouped by doctor id, name taken from the first row.
        var lines = bills.Select(b => (Doctor: b.Appointment!.Slot!.Doctor!, Bill: (decimal?)b.Amount, Advance: (AdvancePayment?)null))
            .Concat(advances.Select(p => (Doctor: p.Appointment!.Slot!.Doctor!, Bill: (decimal?)null, Advance: (AdvancePayment?)p)));
        return new AdminCollectionsViewModel
        {
            From = fromDate,
            To = toDate,
            Bills = bills,
            Advances = advances,
            ByDoctor = lines.GroupBy(l => l.Doctor.DoctorId)
                .Select(g =>
                {
                    var paidAdvances = g.Where(l => l.Advance is not null).Select(l => l.Advance!).ToList();
                    var kept = paidAdvances.Where(AdminCollectionsViewModel.IsKeptAdvance).ToList();
                    return new AdminCollectionRow
                    {
                        DoctorId = g.Key,
                        Doctor = g.First().Doctor.Name,
                        Department = g.First().Doctor.Department?.Name ?? "",
                        Bills = g.Count(l => l.Bill.HasValue),
                        BillAmount = g.Sum(l => l.Bill ?? 0),
                        Advances = paidAdvances.Count,
                        AdvanceAmount = paidAdvances.Sum(p => p.Amount),
                        KeptAdvances = kept.Count,
                        KeptAdvanceAmount = kept.Sum(p => p.Amount)
                    };
                })
                .OrderByDescending(r => r.Amount).ToList()
        };
    }

    #endregion

    #region Revenue report: daily, weekly, monthly, yearly PDF (FEATURE 39)

    // period: daily, weekly, monthly or yearly. date: any day in that period (a month as 2026-12, a year as 2026).
    public async Task<IActionResult> Revenue(string? period, string? date)
    {
        var report = await BuildRevenueAsync(period, date);

        // Only the time and the amount of every payment are read here.
        var payments = await _context.Bills.Select(b => new { Time = b.PaidAt, b.Amount }).ToListAsync();
        payments.AddRange(await _context.AdvancePayments
            .Where(p => p.Status == AdvanceStatuses.Verified && p.CheckedAt != null)
            .Select(p => new { Time = p.CheckedAt!.Value, p.Amount }).ToListAsync());
        var byDay = payments.Select(p => (Day: AdminRevenueViewModel.LocalDay(p.Time), p.Amount)).ToList();

        var today = DateOnly.FromDateTime(DateTime.Today);
        string[] labels = ["Today", "This week", "This month", "This year"];
        report.Current = AdminRevenueViewModel.Periods.Select((name, i) =>
        {
            var (_, from, to) = AdminRevenueViewModel.PeriodOf(name, null, today);
            return (name, labels[i], byDay.Where(p => p.Day >= from && p.Day <= to).Sum(p => p.Amount));
        }).ToList();
        report.LastPaymentDay = byDay.Where(p => p.Day <= report.To).Select(p => (DateOnly?)p.Day).Max();

        var pending = await _context.AdvancePayments.Where(p => p.Status == AdvanceStatuses.Pending)
            .Select(p => p.Amount).ToListAsync();
        report.PendingCount = pending.Count;
        report.PendingTotal = pending.Sum();
        return View(report);
    }

    // The same report as a PDF. Opens in the browser; with download=true the browser saves the file.
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> RevenuePdf(string? period, string? date, [FromServices] IWebHostEnvironment environment, bool download = false)
    {
        var report = await BuildRevenueAsync(period, date);
        var logoPath = Path.Combine(environment.WebRootPath, "images", "comfort-brand.png");
        var logo = System.IO.File.Exists(logoPath) ? await System.IO.File.ReadAllBytesAsync(logoPath) : null;

        var disposition = new ContentDispositionHeaderValue(download ? "attachment" : "inline");
        disposition.SetHttpFileName(RevenueReportPdf.FileName(report));
        Response.Headers.ContentDisposition = disposition.ToString();
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(RevenueReportPdf.Create(report, User.Identity!.Name!, logo), "application/pdf");
    }

    private async Task<AdminRevenueViewModel> BuildRevenueAsync(string? period, string? date)
    {
        var (name, from, to) = AdminRevenueViewModel.PeriodOf(period, date, DateOnly.FromDateTime(DateTime.Today));
        return new AdminRevenueViewModel { Period = name, From = from, To = to, Money = await LoadCollectionsAsync(from, to) };
    }

    #endregion

    #region Helpers

    private IQueryable<Appointment> AppointmentQuery() => _context.Appointments
        .Include(a => a.Patient)
        .Include(a => a.Bill)
        .Include(a => a.Advance)
        .Include(a => a.Slot!).ThenInclude(s => s.Doctor!).ThenInclude(d => d.Department);

    private IActionResult BackTo(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Appointments));

    private async Task<AdminDoctorFormViewModel> WithDepartmentsAsync(AdminDoctorFormViewModel input)
    {
        input.Departments = await _context.Departments.Where(d => d.IsActive).OrderBy(d => d.Name).ToListAsync();
        return input;
    }

    private IActionResult AccountForm(AdminAccountFormViewModel input, string heading)
    {
        input.Heading = heading;
        // The password is never sent back to the page.
        input.Password = input.ConfirmPassword = string.Empty;
        return View("AccountForm", input);
    }

    // Creates a sign-in account with one role. Returns null and adds the errors to the page when it fails.
    private async Task<IdentityUser?> CreateAccountAsync(string email, string password, string role, string errorKey)
    {
        var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await _userManager.CreateAsync(user, password);
        var result = created.Succeeded ? await _userManager.AddToRoleAsync(user, role) : created;
        if (result.Succeeded) return user;
        foreach (var error in result.Errors) ModelState.AddModelError(errorKey, error.Description);
        return null;
    }

    private async Task<string?> StaffRoleOfAsync(IdentityUser user)
    {
        foreach (var role in StaffRoles)
            if (await _userManager.IsInRoleAsync(user, role)) return role;
        return null;
    }

    // Disabled by the admin = locked until the far future (a short lock after wrong passwords is not "disabled").
    private static bool IsDisabled(IdentityUser user) => user.LockoutEnd.HasValue && user.LockoutEnd.Value.Year >= 9000;

    private static string RoleTitle(string role) => role == "BillingStaff" ? "billing staff" : "receptionist";

    #endregion
}
