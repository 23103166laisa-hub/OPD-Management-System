namespace OPDManagementSystem.Data;

// FEATURE 30: The advance rule in one place - how much the patient pays when booking online.
public static class AdvancePolicy
{
    public const int Percent = 20;

    // 20% of the fee, rounded to whole Tk.
    public static decimal AmountFor(decimal consultationFee) =>
        decimal.Round(consultationFee * Percent / 100m, 0, MidpointRounding.AwayFromZero);

    public static readonly string[] Methods = ["bKash", "Nagad"];

    // Shown when the patient cancels or does not come.
    public const string NoRefundNote = "The advance is not refunded if you cancel or do not come; it goes to the doctor.";
}
