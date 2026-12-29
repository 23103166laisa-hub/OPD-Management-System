using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models;

// FEATURE 30: The 20% advance a patient pays by bKash or Nagad when booking an appointment online.
// It holds the slot. If the patient does not come, the advance is not refunded and the doctor keeps it.
public class AdvancePayment
{
    public int AdvancePaymentId { get; set; }

    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }

    // The doctor's fee when the patient booked, and 20% of it.
    public decimal ConsultationFee { get; set; }
    public decimal Amount { get; set; }

    // "bKash" or "Nagad".
    [Required, StringLength(10)]
    public string Method { get; set; } = string.Empty;

    // The mobile number the patient sent the money from.
    [Required, StringLength(11)]
    public string SenderNumber { get; set; } = string.Empty;

    // The Transaction ID (TrxID) from the bKash/Nagad message. The same TrxID cannot be used twice.
    [Required, StringLength(20)]
    public string TransactionId { get; set; } = string.Empty;

    // FEATURE 31: Pending -> Verified (reception found the money) or Rejected (no such payment).
    [Required, StringLength(10)]
    public string Status { get; set; } = AdvanceStatuses.Pending;

    // UTC time the patient sent the form.
    public DateTime SubmittedAt { get; set; }

    // Email of the receptionist who checked it, and when (UTC).
    [StringLength(256)]
    public string? CheckedBy { get; set; }
    public DateTime? CheckedAt { get; set; }
}

public static class AdvanceStatuses
{
    public const string Pending = "Pending";
    public const string Verified = "Verified";
    public const string Rejected = "Rejected";
}
