using System.Globalization;

namespace OPDManagementSystem.Models.ViewModels;

// FEATURE 39: Daily, weekly, monthly and yearly revenue. Used by the page and by the PDF.
// Revenue = money received: bills collected by billing staff + verified online advances.
public class AdminRevenueViewModel
{
    public static readonly string[] Periods = ["daily", "weekly", "monthly", "yearly"];

    public string Period { get; set; } = "daily";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public AdminCollectionsViewModel Money { get; set; } = new();

    // Only for the page: revenue of today, this week, this month and this year, shown together at the top.
    public List<(string Period, string Label, decimal Total)> Current { get; set; } = [];
    // The newest day with a payment, up to the end of the shown period. Used when the shown period is empty.
    public DateOnly? LastPaymentDay { get; set; }
    // Online advances that reception has not verified yet. They are not revenue until they are verified.
    public int PendingCount { get; set; }
    public decimal PendingTotal { get; set; }

    public string Title => char.ToUpperInvariant(Period[0]) + Period[1..] + " revenue";

    public string PeriodText => Period switch
    {
        "weekly" => $"{Text(From, "dd MMM yyyy")} - {Text(To, "dd MMM yyyy")}",
        "monthly" => Text(From, "MMMM yyyy"),
        "yearly" => $"Year {Text(From, "yyyy")}",
        _ => Text(From, "dddd, dd MMM yyyy")
    };

    // Any day of the period before and after this one, for the Previous and Next buttons.
    public DateOnly Previous => From.AddDays(-1);
    public DateOnly Next => To.AddDays(1);
    public bool HasNext => To < DateOnly.FromDateTime(DateTime.Today);

    // Advances of patients who cancelled or did not come. They are already inside the total.
    public decimal KeptTotal => Money.Advances.Where(AdminCollectionsViewModel.IsKeptAdvance).Sum(a => a.Amount);

    // First and last day of the asked period. A week is Saturday to Friday. A wrong or future date becomes today.
    public static (string Period, DateOnly From, DateOnly To) PeriodOf(string? period, string? date, DateOnly today)
    {
        var name = Periods.Contains(period) ? period! : "daily";
        string[] formats = ["yyyy-MM-dd", "yyyy-MM", "yyyy"];
        if (!DateOnly.TryParseExact(date, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || day > today || day.Year < 2000)
            day = today;

        switch (name)
        {
            case "weekly":
                // Saturday = 0 days back, Sunday = 1, ... Friday = 6.
                var start = day.AddDays(-(((int)day.DayOfWeek + 1) % 7));
                return (name, start, start.AddDays(6));
            case "monthly":
                var month = new DateOnly(day.Year, day.Month, 1);
                return (name, month, month.AddMonths(1).AddDays(-1));
            case "yearly":
                return (name, new DateOnly(day.Year, 1, 1), new DateOnly(day.Year, 12, 31));
            default:
                return (name, day, day);
        }
    }

    // One line for each day (weekly, monthly) or each month (yearly). Days that have not come yet are left out.
    public List<AdminRevenueRow> Rows()
    {
        var byMonth = Period == "yearly";
        DateOnly Key(DateTime utc)
        {
            var day = LocalDay(utc);
            return byMonth ? new DateOnly(day.Year, day.Month, 1) : day;
        }
        var bills = Money.Bills.ToLookup(b => Key(b.PaidAt));
        var advances = Money.Advances.ToLookup(a => Key(a.CheckedAt!.Value));

        var rows = new List<AdminRevenueRow>();
        var today = DateOnly.FromDateTime(DateTime.Today);
        for (var day = From; day <= To && day <= today; day = byMonth ? day.AddMonths(1) : day.AddDays(1))
        {
            rows.Add(new AdminRevenueRow
            {
                Label = Text(day, byMonth ? "MMMM yyyy" : "ddd, dd MMM yyyy"),
                Bills = bills[day].Count(),
                BillAmount = bills[day].Sum(b => b.Amount),
                Advances = advances[day].Count(),
                AdvanceAmount = advances[day].Sum(a => a.Amount)
            });
        }
        return rows;
    }

    // Daily report: every payment of the day, in time order.
    public List<AdminRevenuePayment> Payments() =>
        Money.Bills.Select(b => new AdminRevenuePayment(Local(b.PaidAt), $"Bill #{b.BillId}", b.Appointment!, b.Amount))
            .Concat(Money.Advances.Select(a => new AdminRevenuePayment(Local(a.CheckedAt!.Value), $"Advance ({a.Method})", a.Appointment!, a.Amount)))
            .OrderBy(p => p.Time).ToList();

    // Times are saved in UTC.
    private static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
    public static DateOnly LocalDay(DateTime utc) => DateOnly.FromDateTime(Local(utc));
    private static string Text(DateOnly day, string format) => day.ToString(format, CultureInfo.InvariantCulture);
}

public class AdminRevenueRow
{
    public string Label { get; set; } = string.Empty;
    public int Bills { get; set; }
    public decimal BillAmount { get; set; }
    public int Advances { get; set; }
    public decimal AdvanceAmount { get; set; }
    public decimal Total => BillAmount + AdvanceAmount;
}

public record AdminRevenuePayment(DateTime Time, string Type, Appointment Visit, decimal Amount);
