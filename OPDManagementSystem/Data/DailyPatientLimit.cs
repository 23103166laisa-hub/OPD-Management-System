using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Data;

// FEATURE 23: Daily patient limit check. Used by every booking: patient booking, walk-in booking and reschedule.
public static class DailyPatientLimit
{
    public const string FullMessage = "This doctor has reached the daily patient limit for that date. Choose another date or doctor.";

    // Booked, Approved and Completed visits use a place. Cancelled visits do not.
    public static async Task<int> CountAsync(OPDContext context, int doctorId, DateOnly date, int? ignoreAppointmentId = null)
    {
        var start = date.ToDateTime(TimeOnly.MinValue);
        var end = start.AddDays(1);
        return await context.Appointments.CountAsync(a => a.Slot!.DoctorId == doctorId
            && a.Slot.StartsAt >= start && a.Slot.StartsAt < end
            && a.Status != AppointmentStatuses.Cancelled
            && (ignoreAppointmentId == null || a.AppointmentId != ignoreAppointmentId));
    }

    // true = the doctor already has as many patients on that date as the admin allows.
    public static async Task<bool> IsFullAsync(OPDContext context, int doctorId, DateOnly date, int? ignoreAppointmentId = null)
    {
        var limit = await context.Doctors.Where(d => d.DoctorId == doctorId)
            .Select(d => d.DailyPatientLimit).SingleOrDefaultAsync();
        return await CountAsync(context, doctorId, date, ignoreAppointmentId) >= limit;
    }
}
