using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Data;
using OPDManagementSystem.Models;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Controllers;

// FEATURE 19: Billing staff receive the patient's offline payment after the consultation.
[Authorize(Roles = "BillingStaff")]
public class BillingController : Controller
{
    private readonly OPDContext _context;

    public BillingController(OPDContext context)
    {
        _context = context;
    }

    #region Billing desk: completed visits waiting for payment (FEATURE 19)

    public async Task<IActionResult> Index(string? search)
    {
        // FEATURE 19: Only visits the doctor has Completed and that have no bill yet.
        var query = AppointmentQuery().Where(a => a.Status == AppointmentStatuses.Completed && a.Bill == null);
        var term = search?.Trim();
        if (!string.IsNullOrWhiteSpace(term))
        {
            query = query.Where(a => a.Patient!.Name.Contains(term) || a.Patient.Phone.Contains(term));
        }

        return View(new BillingDeskViewModel
        {
            SearchTerm = term,
            Appointments = await query.OrderByDescending(a => a.Slot!.StartsAt).ToListAsync()
        });
    }

    #endregion

    #region Receive payment (FEATURE 19)

    [HttpGet]
    public async Task<IActionResult> Collect(int id)
    {
        var appointment = await FindCompletedAsync(id);
        if (appointment is null) return NotFound();
        if (appointment.Bill is not null) return RedirectToAction(nameof(Receipt), new { id = appointment.Bill.BillId });
        var model = new CollectPaymentViewModel { Appointment = appointment };
        // FEATURE 32: The amount box starts with the fee minus the verified advance.
        if (model.Remaining > 0) model.Amount = model.Remaining;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Collect(int id, CollectPaymentViewModel input)
    {
        var appointment = await FindCompletedAsync(id);
        if (appointment is null) return NotFound();
        if (appointment.Bill is not null) return AlreadyPaid();
        if (!ModelState.IsValid)
        {
            input.Appointment = appointment;
            return View(input);
        }

        var bill = new Bill
        {
            AppointmentId = appointment.AppointmentId,
            Amount = decimal.Round(input.Amount!.Value, 2),
            PaidAt = DateTime.UtcNow,
            CollectedBy = User.Identity!.Name!
        };
        _context.Bills.Add(bill);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // FEATURE 19: Two staff saved at the same moment; the unique index keeps only the first bill.
            if (!await _context.Bills.AsNoTracking().AnyAsync(b => b.AppointmentId == id)) throw;
            return AlreadyPaid();
        }

        TempData["SuccessMessage"] = $"Payment received from {appointment.Patient?.Name}.";
        return RedirectToAction(nameof(Receipt), new { id = bill.BillId });
    }

    #endregion

    #region Paid bills and receipt (FEATURE 19)

    public async Task<IActionResult> Paid(DateOnly? date)
    {
        var selectedDate = date ?? DateOnly.FromDateTime(DateTime.Today);
        // PaidAt is stored in UTC, so the local day is converted before comparing.
        var start = selectedDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
        var end = selectedDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).AddDays(1).ToUniversalTime();
        return View(new PaidBillsViewModel
        {
            SelectedDate = selectedDate,
            Bills = await BillQuery().Where(b => b.PaidAt >= start && b.PaidAt < end)
                .OrderByDescending(b => b.PaidAt).ToListAsync()
        });
    }

    public async Task<IActionResult> Receipt(int id)
    {
        var bill = await BillQuery().SingleOrDefaultAsync(b => b.BillId == id);
        return bill is null ? NotFound() : View(bill);
    }

    #endregion

    #region Helpers

    private IActionResult AlreadyPaid()
    {
        TempData["ErrorMessage"] = "This visit has already been paid.";
        return RedirectToAction(nameof(Index));
    }

    private Task<Appointment?> FindCompletedAsync(int id) =>
        AppointmentQuery().SingleOrDefaultAsync(a => a.AppointmentId == id && a.Status == AppointmentStatuses.Completed);

    private IQueryable<Appointment> AppointmentQuery() => _context.Appointments
        .Include(a => a.Patient)
        .Include(a => a.Bill)
        .Include(a => a.Advance)
        .Include(a => a.Slot!).ThenInclude(s => s.Doctor!).ThenInclude(d => d.Department);

    private IQueryable<Bill> BillQuery() => _context.Bills
        .Include(b => b.Appointment!).ThenInclude(a => a.Patient)
        .Include(b => b.Appointment!).ThenInclude(a => a.Advance)
        .Include(b => b.Appointment!).ThenInclude(a => a.Slot!).ThenInclude(s => s.Doctor!).ThenInclude(d => d.Department);

    #endregion
}
