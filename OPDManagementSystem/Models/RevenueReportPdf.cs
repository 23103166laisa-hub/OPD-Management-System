using System.Globalization;
using OPDManagementSystem.Models.ViewModels;

namespace OPDManagementSystem.Models;

// FEATURE 39: The admin's daily, weekly, monthly or yearly revenue as an A4 PDF. PdfWriter.cs does the drawing.
public static class RevenueReportPdf
{
    public static string FileName(AdminRevenueViewModel report) => "Revenue-" + report.Period + "-" + (report.Period switch
    {
        "yearly" => report.From.ToString("yyyy", CultureInfo.InvariantCulture),
        "monthly" => report.From.ToString("yyyy-MM", CultureInfo.InvariantCulture),
        _ => report.From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
    }) + ".pdf";

    public static byte[] Create(AdminRevenueViewModel report, string preparedBy, byte[]? logoPng)
    {
        var money = report.Money;
        var pdf = new PdfWriter($"{report.Title} - {report.PeriodText}", logoPng, "Revenue = bills received + verified online advances.");
        pdf.Letterhead("Comfort Hospital & Diagnostic Centre", "Outpatient Department", report.Title.ToUpperInvariant() + " REPORT");
        pdf.DetailRow("Period", report.PeriodText, "Made on", DateTime.Now.ToString("dd MMM yyyy, hh:mm tt", CultureInfo.InvariantCulture));
        pdf.DetailRow("Made by", Name(preparedBy, "Admin"), "", "");
        pdf.Rule();

        pdf.Table("Summary", [("Source", 255, false), ("Payments", 100, true), ("Amount (Tk)", 140, true)],
        [
            ["Bills received by billing staff", money.Bills.Count.ToString(), Taka(money.BillTotal)],
            ["Online advances verified by reception", money.Advances.Count.ToString(), Taka(money.AdvanceTotal)]
        ], ["Total revenue", (money.Bills.Count + money.Advances.Count).ToString(), Taka(money.Total)]);
        if (report.KeptTotal > 0)
            pdf.Section("Note", [$"{Taka(report.KeptTotal)} Tk of the advances is from patients who cancelled or did not come. It is not refunded and is included in the total."], numbered: false);

        if (report.Period == "daily")
        {
            var payments = report.Payments();
            if (payments.Count > 0)
                pdf.Table("Payments of the day", [("Time", 60, false), ("Type", 105, false), ("Patient", 120, false), ("Doctor", 125, false), ("Amount (Tk)", 85, true)],
                    payments.Select(p => new[]
                    {
                        p.Time.ToString("hh:mm tt", CultureInfo.InvariantCulture), p.Type,
                        Name(p.Visit.Patient?.Name, $"Patient #{p.Visit.PatientId}"),
                        Name(p.Visit.Slot?.Doctor?.Name, $"Doctor #{p.Visit.Slot?.DoctorId}"), Taka(p.Amount)
                    }).ToList(), ["Total", "", "", "", Taka(money.Total)]);
        }
        else
        {
            pdf.Table(report.Period == "yearly" ? "Month by month" : "Day by day",
                [(report.Period == "yearly" ? "Month" : "Date", 135, false), ("Bills", 45, true), ("Bill amount (Tk)", 110, true), ("Advances", 60, true), ("Advance (Tk)", 70, true), ("Total (Tk)", 75, true)],
                report.Rows().Select(r => new[]
                {
                    r.Label, r.Bills.ToString(), Taka(r.BillAmount), r.Advances.ToString(), Taka(r.AdvanceAmount), Taka(r.Total)
                }).ToList(),
                ["Total", money.Bills.Count.ToString(), Taka(money.BillTotal), money.Advances.Count.ToString(), Taka(money.AdvanceTotal), Taka(money.Total)]);
        }

        if (money.ByDoctor.Count > 0)
            pdf.Table("By doctor", [("Doctor", 145, false), ("Department", 110, false), ("Bills (Tk)", 80, true), ("Advances (Tk)", 80, true), ("Total (Tk)", 80, true)],
                money.ByDoctor.Select(r => new[]
                {
                    Name(r.Doctor, $"Doctor #{r.DoctorId}"), Name(r.Department, "-"), Taka(r.BillAmount), Taka(r.AdvanceAmount), Taka(r.Amount)
                }).ToList(), ["Total", "", Taka(money.BillTotal), Taka(money.AdvanceTotal), Taka(money.Total)]);

        return pdf.Save();
    }

    private static string Taka(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);

    // The built-in PDF fonts have no Bangla letters, so a Bangla name is shown by its number instead.
    private static string Name(string? name, string otherwise) => PdfWriter.CanWrite(name) ? name ?? otherwise : otherwise;
}
