using System.Globalization;
using System.Text;

namespace OPDManagementSystem.Models;

// FEATURE 37, 39: Small PDF writer for the prescription and the revenue report. No extra NuGet package is used.
// A PDF page is a list of drawing commands: "put this text at x, y" and "draw a line from here to there".
// Measurements are in points (A4 = 595 x 842) and y counts up from the bottom of the page.
// The writer keeps the current height on the page and starts a new page when there is no space.
public sealed class PdfWriter
{
    private const double PageWidth = 595, PageHeight = 842, Left = 50, Right = 545, Bottom = 70;
    private const string Teal = "0.09 0.46 0.39", Orange = "0.93 0.42 0.13", Dark = "0.13 0.20 0.27", Grey = "0.42 0.47 0.52";

    // Letter widths of the built-in Helvetica fonts for the characters from space to ~ (1000 = the font size).
    private static readonly int[] RegularWidths =
    [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584
    ];
    private static readonly int[] BoldWidths =
    [
        278, 333, 474, 556, 556, 889, 722, 238, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 333, 333, 584, 584, 584, 611,
        975, 722, 722, 722, 722, 667, 611, 778, 722, 278, 556, 722, 611, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 333, 278, 333, 584, 556,
        333, 556, 611, 556, 611, 556, 333, 611, 611, 278, 278, 556, 278, 889, 611, 611,
        611, 611, 389, 556, 333, 611, 556, 778, 556, 556, 500, 389, 280, 389, 584
    ];
    // Common typed symbols that have their own number in the PDF (Windows-1252) character set.
    private static readonly Dictionary<char, char> Symbols = new()
    {
        ['€'] = '\u0080', ['…'] = '\u0085', ['‘'] = '\u0091', ['’'] = '\u0092', ['“'] = '\u0093',
        ['”'] = '\u0094', ['•'] = '\u0095', ['–'] = '\u0096', ['—'] = '\u0097', ['™'] = '\u0099'
    };

    private readonly string _title, _footer;
    private readonly byte[]? _logo;
    private readonly int _logoWidth, _logoHeight;
    private readonly List<StringBuilder> _pages = [];
    private StringBuilder _page = null!;
    private double _y;

    public PdfWriter(string title, byte[]? logoPng, string footer)
    {
        _title = title;
        _footer = footer;
        _logo = ReadPng(logoPng, out _logoWidth, out _logoHeight);
        NewPage();
    }

    // True when the built-in PDF fonts can write this text.
    public static bool CanWrite(string? text) => (text ?? string.Empty).All(IsSupported);

    public static bool IsSupported(char c) => c is >= ' ' and <= '~' or >= '¡' and <= 'ÿ' || Symbols.ContainsKey(c);

    public void Letterhead(string hospital, string department, string heading)
    {
        var textLeft = Left;
        if (_logo is not null)
        {
            Draw($"q 62 0 0 62 {N(Left)} {N(_y - 56)} cm /Logo Do Q");
            textLeft += 74;
        }
        Text(hospital, textLeft, _y - 20, 18, bold: true, Teal);
        Text(department, textLeft, _y - 37, 10.5, bold: false, Grey);
        Text(heading, Right - Width(heading, 11, true), _y - 37, 11, bold: true, Orange);
        _y -= 66;
        Line(Left, Right, _y, 2, Orange);
        _y -= 24;
    }

    public void DetailRow(string label1, string? value1, string label2, string? value2)
    {
        var first = Wrap(value1, 215, 10.5, false);
        var second = Wrap(value2, 130, 10.5, false);
        if (label1.Length > 0) Text(label1 + ":", Left, _y, 10.5, bold: true, Dark);
        if (label2.Length > 0) Text(label2 + ":", 345, _y, 10.5, bold: true, Dark);
        for (var i = 0; i < first.Count; i++) Text(first[i], Left + 75, _y - i * 14, 10.5, bold: false, Dark);
        for (var i = 0; i < second.Count; i++) Text(second[i], 415, _y - i * 14, 10.5, bold: false, Dark);
        _y -= Math.Max(1, Math.Max(first.Count, second.Count)) * 14 + 4;
    }

    public void Rule()
    {
        Line(Left, Right, _y + 4, 0.7, "0.80 0.84 0.87");
        _y -= 20;
    }

    // An empty section is left out of the PDF.
    public void Section(string heading, List<string> lines, bool numbered)
    {
        if (lines.Count == 0) return;
        EnsureSpace(45);
        Text(heading, Left, _y, 12.5, bold: true, Teal);
        _y -= 20;
        for (var i = 0; i < lines.Count; i++)
        {
            var indent = numbered ? 22 : 0;
            var first = true;
            foreach (var part in Wrap(lines[i], Right - Left - indent, 11, false))
            {
                EnsureSpace(16);
                if (numbered && first) Text($"{i + 1}.", Left, _y, 11, bold: true, Dark);
                Text(part, Left + indent, _y, 11, bold: false, Dark);
                _y -= 16;
                first = false;
            }
            if (numbered) _y -= 3;
        }
        _y -= 14;
    }

    // A table with a coloured heading row. The heading is repeated on every new page. totals = bold last row (optional).
    // Width is in points; the widths of one table add up to 495. Right = numbers, lined up on the right side.
    public void Table(string title, (string Heading, double Width, bool Right)[] columns, List<string[]> rows, string[]? totals)
    {
        EnsureSpace(75);
        Text(title, Left, _y, 12.5, bold: true, Teal);
        _y -= 12;
        TableHeading(columns);
        foreach (var row in rows) TableRow(columns, row, bold: false);
        if (totals is not null) TableRow(columns, totals, bold: true);
        _y -= 24;
    }

    private void TableHeading((string Heading, double Width, bool Right)[] columns)
    {
        Draw($"0.91 0.96 0.94 rg {N(Left)} {N(_y - 18)} {N(Right - Left)} 18 re f");
        _y -= 12.5;
        var x = Left;
        foreach (var column in columns)
        {
            Text(column.Heading, column.Right ? x + column.Width - 5 - Width(column.Heading, 9, true) : x + 5, _y, 9, bold: true, Dark);
            x += column.Width;
        }
        _y -= 5.5;
    }

    private void TableRow((string Heading, double Width, bool Right)[] columns, string[] cells, bool bold)
    {
        var parts = columns.Select((column, i) => Wrap(cells[i], column.Width - 10, 9, bold)).ToArray();
        var height = Math.Max(1, parts.Max(p => p.Count)) * 11 + 6;
        if (_y - height < Bottom)
        {
            NewPage();
            TableHeading(columns);
        }
        if (bold) Line(Left, Right, _y, 1, Teal);
        var x = Left;
        for (var i = 0; i < columns.Length; i++)
        {
            for (var n = 0; n < parts[i].Count; n++)
            {
                var part = parts[i][n];
                Text(part, columns[i].Right ? x + columns[i].Width - 5 - Width(part, 9, bold) : x + 5, _y - 12 - n * 11, 9, bold, Dark);
            }
            x += columns[i].Width;
        }
        _y -= height;
        Line(Left, Right, _y, 0.4, "0.86 0.89 0.91");
    }

    public void Signature(string name, string? specialty)
    {
        EnsureSpace(95);
        _y -= 50;
        Line(365, Right, _y, 0.8, Dark);
        Text("Doctor's signature", 365, _y - 13, 9, bold: false, Grey);
        var y = _y - 27;
        foreach (var part in Wrap(name, 180, 10.5, true)) { Text(part, 365, y, 10.5, bold: true, Dark); y -= 13; }
        foreach (var part in Wrap(specialty, 180, 9, false)) { Text(part, 365, y, 9, bold: false, Grey); y -= 11; }
        _y = y;
    }

    // Writes all parts into one file: catalog, page list, fonts, logo, then two objects for every page.
    public byte[] Save()
    {
        for (var i = 0; i < _pages.Count; i++)
        {
            _page = _pages[i];
            Line(Left, Right, 48, 0.5, "0.80 0.84 0.87");
            Text(_footer, Left, 35, 8, bold: false, Grey);
            var number = $"{_title}  |  Page {i + 1} of {_pages.Count}";
            Text(number, Right - Width(number, 8, false), 35, 8, bold: false, Grey);
        }

        using var file = new MemoryStream();
        var offsets = new List<long>();
        void Write(string text) => file.Write(Encoding.Latin1.GetBytes(text));
        void Begin() { offsets.Add(file.Position); Write($"{offsets.Count} 0 obj\n"); }

        const int firstPage = 7;
        Write("%PDF-1.4\n%âãÏÓ\n");
        Begin(); Write("<< /Type /Catalog /Pages 2 0 R /ViewerPreferences << /DisplayDocTitle true >> >>\nendobj\n");
        Begin(); Write($"<< /Type /Pages /Count {_pages.Count} /Kids [{string.Join(' ', _pages.Select((_, i) => $"{firstPage + i * 2} 0 R"))}] >>\nendobj\n");
        Begin(); Write("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n");
        Begin(); Write("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n");
        Begin(); Write($"<< /Title ({Escape(_title)}) /Producer (OPD Management System) >>\nendobj\n");
        Begin();
        if (_logo is null) Write("null\nendobj\n");
        else
        {
            Write($"<< /Type /XObject /Subtype /Image /Width {_logoWidth} /Height {_logoHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 "
                + $"/Filter /FlateDecode /DecodeParms << /Predictor 15 /Colors 3 /BitsPerComponent 8 /Columns {_logoWidth} >> /Length {_logo.Length} >>\nstream\n");
            file.Write(_logo);
            Write("\nendstream\nendobj\n");
        }
        var logo = _logo is null ? "" : " /XObject << /Logo 6 0 R >>";
        for (var i = 0; i < _pages.Count; i++)
        {
            var content = _pages[i].ToString();
            Begin(); Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {N(PageWidth)} {N(PageHeight)}] /Contents {firstPage + i * 2 + 1} 0 R "
                + $"/Resources << /Font << /F1 3 0 R /F2 4 0 R >>{logo} >> >>\nendobj\n");
            // One Latin1 character is one byte, so the text length is also the byte length.
            Begin(); Write($"<< /Length {content.Length} >>\nstream\n{content}\nendstream\nendobj\n");
        }

        // The table at the end tells the PDF reader where every object starts.
        var table = file.Position;
        Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets) Write($"{offset:D10} 00000 n \n");
        Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R /Info 5 0 R >>\nstartxref\n{table}\n%%EOF\n");
        return file.ToArray();
    }

    private void NewPage()
    {
        _page = new StringBuilder();
        _pages.Add(_page);
        _y = PageHeight - 45;
    }

    private void EnsureSpace(double height)
    {
        if (_y - height < Bottom) { NewPage(); _y -= 15; }
    }

    private void Draw(string command) => _page.Append(command).Append('\n');

    private void Text(string text, double x, double y, double size, bool bold, string color) =>
        Draw($"BT {color} rg /{(bold ? "F2" : "F1")} {N(size)} Tf {N(x)} {N(y)} Td ({Escape(text)}) Tj ET");

    private void Line(double from, double to, double y, double thickness, string color) =>
        Draw($"{color} RG {N(thickness)} w {N(from)} {N(y)} m {N(to)} {N(y)} l S");

    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static double Width(string text, double size, bool bold)
    {
        var widths = bold ? BoldWidths : RegularWidths;
        return text.Sum(c => c is >= ' ' and <= '~' ? widths[c - ' '] : 1000) * size / 1000;
    }

    // Breaks a long text into lines that fit. A single word that is too long is cut into pieces.
    private static List<string> Wrap(string? text, double maxWidth, double size, bool bold)
    {
        var lines = new List<string>();
        var line = string.Empty;
        foreach (var word in (text ?? string.Empty).Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var next = line.Length == 0 ? word : line + " " + word;
            if (Width(next, size, bold) <= maxWidth) { line = next; continue; }
            if (line.Length > 0) lines.Add(line);
            line = word;
            while (Width(line, size, bold) > maxWidth)
            {
                var length = line.Length;
                while (length > 1 && Width(line[..length], size, bold) > maxWidth) length--;
                lines.Add(line[..length]);
                line = line[length..];
            }
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    private static string Escape(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c is '(' or ')' or '\\') result.Append('\\').Append(c);
            else result.Append(Symbols.TryGetValue(c, out var code) ? code : c);
        }
        return result.ToString();
    }

    // PNG and PDF compress pictures the same way, so the picture data of a plain RGB PNG is copied as it is.
    // Any other kind of PNG returns null and the PDF is made without a logo.
    private static byte[]? ReadPng(byte[]? png, out int width, out int height)
    {
        width = height = 0;
        if (png is null || png.Length < 33 || png[24] != 8 || png[25] != 2 || png[28] != 0) return null;
        width = ReadInt(png, 16);
        height = ReadInt(png, 20);
        using var data = new MemoryStream();
        for (var at = 8; at + 12 <= png.Length;)
        {
            var length = ReadInt(png, at);
            if (length < 0 || at + 12 + length > png.Length) return null;
            if (Encoding.ASCII.GetString(png, at + 4, 4) == "IDAT") data.Write(png, at + 8, length);
            at += 12 + length;
        }
        return data.Length == 0 ? null : data.ToArray();
    }

    private static int ReadInt(byte[] bytes, int at) =>
        (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
}
