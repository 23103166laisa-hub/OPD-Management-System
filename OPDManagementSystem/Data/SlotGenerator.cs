using Microsoft.EntityFrameworkCore;
using OPDManagementSystem.Models;

namespace OPDManagementSystem.Data;

// FEATURE 02: Makes the appointment slots (times) for every active doctor.
// Used at app start (DemoDataSeeder) and by the admin after adding a doctor (FEATURE 24) or raising a daily limit (FEATURE 23).
public static class SlotGenerator
{
    public const int DaysAhead = 31;
    public const int MaxDailyLimit = 20;
    public const int SlotMinutes = 20;

    // The first 5 times are the hospital's normal OPD times. More times are used only when the admin
    // sets a doctor's daily limit above 5.
    public static readonly TimeSpan[] Times =
    [
        new(9, 0, 0), new(10, 0, 0), new(11, 0, 0), new(14, 0, 0), new(15, 0, 0),
        new(16, 0, 0), new(17, 0, 0), new(18, 0, 0), new(19, 0, 0), new(20, 0, 0),
        new(9, 30, 0), new(10, 30, 0), new(11, 30, 0), new(14, 30, 0), new(15, 30, 0),
        new(16, 30, 0), new(17, 30, 0), new(18, 30, 0), new(19, 30, 0), new(20, 30, 0)
    ];

    // Creates the missing slots for the next 31 days. Pass a doctorId to do only one doctor.
    public static async Task<int> EnsureSlotsAsync(OPDContext context, int? doctorId = null)
    {
        var doctorQuery = context.Doctors.Where(d => d.IsActive);
        if (doctorId.HasValue) doctorQuery = doctorQuery.Where(d => d.DoctorId == doctorId.Value);
        var doctors = await doctorQuery.ToListAsync();
        if (doctors.Count == 0) return 0;

        // Rooms remain an internal scheduling detail; patients choose a doctor, not a room number.
        foreach (var departmentId in doctors.Select(d => d.DepartmentId).Distinct())
        {
            if (!await context.Rooms.AnyAsync(r => r.DepartmentId == departmentId && r.IsActive))
            {
                context.Rooms.Add(new Room { Name = $"Schedule {departmentId:00}", DepartmentId = departmentId });
            }
        }
        await context.SaveChangesAsync();

        var rooms = await context.Rooms.Where(r => r.IsActive).ToListAsync();
        var doctorIds = doctors.Select(d => d.DoctorId).ToList();
        var rangeStart = DateTime.Today;
        var rangeEnd = rangeStart.AddDays(DaysAhead);
        var existing = await context.AppointmentSlots
            .Where(s => s.StartsAt >= rangeStart && s.StartsAt < rangeEnd && doctorIds.Contains(s.DoctorId))
            .Select(s => new { s.DoctorId, s.RoomId, s.StartsAt })
            .ToListAsync();
        var existingKeys = existing.Select(s => (s.DoctorId, s.RoomId, s.StartsAt)).ToHashSet();

        var added = 0;
        for (var day = 0; day < DaysAhead; day++)
        {
            var date = rangeStart.AddDays(day);
            foreach (var doctor in doctors)
            {
                var room = rooms.First(r => r.DepartmentId == doctor.DepartmentId);
                // FEATURE 23: The number of times per day follows the doctor's daily limit.
                var count = Math.Clamp(doctor.DailyPatientLimit, 1, MaxDailyLimit);
                foreach (var time in Times.Take(count))
                {
                    var startsAt = date.Add(time);
                    // FEATURE 02: Skips past times and slots that already exist, so no duplicate slot is made.
                    var key = (doctor.DoctorId, room.RoomId, startsAt);
                    if (startsAt <= DateTime.Now || existingKeys.Contains(key)) continue;

                    context.AppointmentSlots.Add(new AppointmentSlot
                    {
                        DoctorId = doctor.DoctorId,
                        RoomId = room.RoomId,
                        StartsAt = startsAt,
                        EndsAt = startsAt.AddMinutes(SlotMinutes)
                    });
                    existingKeys.Add(key);
                    added++;
                }
            }
        }

        await context.SaveChangesAsync();
        return added;
    }
}
