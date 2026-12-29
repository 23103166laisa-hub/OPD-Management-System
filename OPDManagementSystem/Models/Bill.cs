using System.ComponentModel.DataAnnotations;

namespace OPDManagementSystem.Models;

// FEATURE 19: One offline payment for one completed appointment.
// A bill row exists only after the money is received, so "no bill" means "not paid yet".
public class Bill
{
    public int BillId { get; set; }

    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }

    public decimal Amount { get; set; }

    public DateTime PaidAt { get; set; }

    // Email of the billing staff member who received the money.
    [Required, StringLength(256)]
    public string CollectedBy { get; set; } = string.Empty;
}
