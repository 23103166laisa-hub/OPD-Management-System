using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace OPDManagementSystem.Models.ViewModels;

public class BillingDeskViewModel
{
    public string? SearchTerm { get; set; }
    public List<Appointment> Appointments { get; set; } = new();
}

public class PaidBillsViewModel
{
    public DateOnly SelectedDate { get; set; }
    public List<Bill> Bills { get; set; } = new();
    public decimal Total => Bills.Sum(b => b.Amount);
}

public class CollectPaymentViewModel
{
    // Loaded from the database by the controller, never from the form.
    [BindNever, ValidateNever]
    public Appointment Appointment { get; set; } = null!;

    // FEATURE 32: Fee, the verified 20% advance, and what is left to pay now (worked out, never from the form).
    [BindNever, ValidateNever]
    public decimal Fee => VerifiedAdvance?.ConsultationFee ?? Appointment?.Slot?.Doctor?.ConsultationFee ?? 0;
    [BindNever, ValidateNever]
    public decimal AdvancePaid => VerifiedAdvance?.Amount ?? 0;
    [BindNever, ValidateNever]
    public decimal Remaining => Math.Max(0, Fee - AdvancePaid);
    private AdvancePayment? VerifiedAdvance =>
        Appointment?.Advance?.Status == AdvanceStatuses.Verified ? Appointment.Advance : null;

    [Required(ErrorMessage = "Enter the amount received.")]
    [Range(1, 1000000, ErrorMessage = "The amount must be between 1 and 1,000,000 Tk.")]
    [Display(Name = "Amount received (Tk)")]
    public decimal? Amount { get; set; }
}
