namespace OPDManagementSystem.Models;

public class Appointment
{
    public int AppointmentId { get; set; }
    public int PatientId { get; set; }
    public patient? Patient { get; set; }
    public int AppointmentSlotId { get; set; }
    public AppointmentSlot? Slot { get; set; }
    public DateTime BookedAt { get; set; }
    public string Status { get; set; } = AppointmentStatuses.Booked;
    // Set after billing staff collect the payment; null means not paid yet.
    public Bill? Bill { get; set; }
    // FEATURE 30: The 20% advance paid by the patient when booking online. Null for walk-in bookings.
    public AdvancePayment? Advance { get; set; }
}

// FEATURE 03: Appointment status flow: Booked -> Approved (reception) -> Completed (doctor), or Cancelled.
public static class AppointmentStatuses
{
    public const string Booked = "Booked";
    public const string Approved = "Approved";
    public const string Cancelled = "Cancelled";
    public const string Completed = "Completed";
}
