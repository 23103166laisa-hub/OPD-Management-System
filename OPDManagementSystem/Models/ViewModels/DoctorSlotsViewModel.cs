namespace OPDManagementSystem.Models.ViewModels;

// FEATURE 40: The doctor's "My slots" page - the times of one day, and a form to add a new time.
public class DoctorSlotsViewModel
{
    public Doctor Doctor { get; set; } = null!;
    public DateOnly Date { get; set; }
    public DateOnly MinDate { get; set; }
    public DateOnly MaxDate { get; set; }
    public List<DoctorSlotRow> Slots { get; set; } = [];
    // Booked, Approved and Completed visits on this date (the daily limit counts these).
    public int PatientCount { get; set; }
    public bool IsPastDay => Date < DateOnly.FromDateTime(DateTime.Today);
}

public class DoctorSlotRow
{
    public AppointmentSlot Slot { get; set; } = null!;
    // true = the doctor added this time; false = one of the hospital's normal times made by the system.
    public bool AddedByDoctor { get; set; }
    // true = no appointment uses this time and it has not started, so the doctor may delete it.
    public bool CanRemove { get; set; }
}
