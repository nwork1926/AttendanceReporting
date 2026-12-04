using AttendanceReporting.Models;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AttendanceReporting.Services;

public class ReportExporter(AttendanceOptions options)
{
    // ---------- shared helpers ----------
    private static string Period(ReportResult r, bool allDates) =>
        allDates ? "All dates" : $"{r.From:dd/MM/yyyy} - {r.To:dd/MM/yyyy}";

    private static string EmployeeLine(ReportResult r) =>
        r.Employees.Count == 1
            ? $"{r.Employees[0].Epf} - {r.Employees[0].Name}   |   {r.Employees[0].Department}   |   {r.Employees[0].Title}".Trim()
            : $"All employees ({r.EmployeeCount})";

    private static string Dur(int m) => m <= 0 ? "" : $"{m / 60}h {m % 60:00}m";
    private static string Hm(DateTime? d) => d == null ? "" : d.Value.ToString("HH:mm");

    private static string PunchText(DailyAttendance x) =>
        string.Join(" | ", x.Punches.Select(p => p.Role == PunchRole.Duplicate
            ? $"DUP {p.Raw.CheckTime:HH:mm:ss}"
            : $"{p.Role.ToString()!.ToUpper()} {p.Raw.CheckTime:HH:mm}"));

    private static List<PunchResult> RawRows(ReportResult r) => r.Data.Days.SelectMany(d => d.Punches).ToList();

    // ---------- Excel ----------
    public byte[] ToExcel(ReportResult r, bool allDates)
    {
        using var wb = new XLWorkbook();

        // Sheet 1: daily summary
        var ws = wb.AddWorksheet("Daily Summary");
        ws.Cell(1, 1).Value = "Attendance Report - Daily Summary";
        ws.Cell(1, 1).Style.Font.Bold = true; ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = "Period: " + Period(r, allDates);
        ws.Cell(3, 1).Value = "Employee: " + EmployeeLine(r);
        ws.Cell(4, 1).Value = $"Office hours {options.WorkStart:hh\\:mm} - {options.WorkEnd:hh\\:mm}; IN/OUT calculated by punch order; duplicates within {options.DuplicateThresholdSeconds}s flagged.";
        ws.Cell(5, 1).Value = "Generated: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm");

        var hr = 7;
        Head(ws, hr, "EPF", "Name", "Department", "Date", "Day", "First IN", "Last OUT",
            "Late (min)", "Early leave (min)", "Worked", "All punches", "Duplicates", "Status");
        var row = hr + 1;
        foreach (var x in r.Data.Days)
        {
            ws.Cell(row, 1).Value = x.Employee.Epf;
            ws.Cell(row, 2).Value = x.Employee.Name ?? "";
            ws.Cell(row, 3).Value = x.Employee.Department ?? "";
            ws.Cell(row, 4).Value = x.Date; ws.Cell(row, 4).Style.DateFormat.Format = "dd/mm/yyyy";
            ws.Cell(row, 5).Value = x.Date.ToString("ddd");
            if (x.FirstIn != null) { ws.Cell(row, 6).Value = x.FirstIn.Value.TimeOfDay; ws.Cell(row, 6).Style.DateFormat.Format = "hh:mm"; }
            if (x.MissingOut) ws.Cell(row, 7).Value = "Missing";
            else if (x.LastOut != null) { ws.Cell(row, 7).Value = x.LastOut.Value.TimeOfDay; ws.Cell(row, 7).Style.DateFormat.Format = "hh:mm"; }
            ws.Cell(row, 8).Value = x.LateMinutes;
            ws.Cell(row, 9).Value = x.EarlyLeaveMinutes;
            if (x.WorkedMinutes > 0) { ws.Cell(row, 10).Value = TimeSpan.FromMinutes(x.WorkedMinutes); ws.Cell(row, 10).Style.DateFormat.Format = "[h]:mm"; }
            ws.Cell(row, 11).Value = PunchText(x);
            ws.Cell(row, 12).Value = x.DuplicateCount;
            ws.Cell(row, 13).Value = x.Status;
            if (x.Status == "Late") ws.Cell(row, 13).Style.Fill.BackgroundColor = XLColor.LightGoldenrodYellow;
            else if (x.Status == "Missing OUT") ws.Cell(row, 13).Style.Fill.BackgroundColor = XLColor.LightSalmon;
            row++;
        }
        if (r.Data.Days.Count > 0)
        {
            row++;
            ws.Cell(row, 1).Value = "Totals"; ws.Cell(row, 1).Style.Font.Bold = true;
            ws.Cell(row, 8).Value = r.Data.Days.Sum(z => z.LateMinutes);
            ws.Cell(row, 9).Value = r.Data.Days.Sum(z => z.EarlyLeaveMinutes);
            ws.Cell(row, 10).Value = TimeSpan.FromMinutes(r.Data.Days.Sum(z => z.WorkedMinutes));
            ws.Cell(row, 10).Style.DateFormat.Format = "[h]:mm";
            ws.Cell(row, 12).Value = r.Data.Days.Sum(z => z.DuplicateCount);
            ws.Range(row, 1, row, 13).Style.Font.Bold = true;
            ws.Cell(row + 1, 1).Value = $"Late days: {r.Data.Days.Count(z => z.LateMinutes > 0)}   Missing OUT: {r.Data.Days.Count(z => z.MissingOut)}   Days with punches: {r.Data.Days.Count(z => z.Status != "No Punch")}   Days without punches: {r.Data.Days.Count(z => z.Status == "No Punch")}";
            ws.Range(hr, 1, row - 2, 13).SetAutoFilter();
        }
        ws.SheetView.FreezeRows(hr);
        ws.Columns(1, 10).AdjustToContents(hr);
        ws.Column(11).Width = 60; ws.Column(12).AdjustToContents(hr); ws.Column(13).AdjustToContents(hr);

        // Sheet 2: raw transactions
        var raw = wb.AddWorksheet("Raw Transactions");
        Head(raw, 1, "EPF", "Name", "Date & time", "Calculated", "Original type", "Verify code", "Machine", "Serial", "Flag");
        var rr = 2;
        foreach (var p in RawRows(r))
        {
            raw.Cell(rr, 1).Value = p.Epf; raw.Cell(rr, 2).Value = p.Name ?? "";
            raw.Cell(rr, 3).Value = p.Raw.CheckTime; raw.Cell(rr, 3).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
            raw.Cell(rr, 4).Value = p.Role?.ToString().ToUpper() ?? "";
            raw.Cell(rr, 5).Value = p.Raw.CheckType ?? "";
            raw.Cell(rr, 6).Value = p.Raw.VerifyCode?.ToString() ?? "";
            raw.Cell(rr, 7).Value = p.Raw.SensorId ?? ""; raw.Cell(rr, 8).Value = p.Raw.Sn ?? "";
            raw.Cell(rr, 9).Value = p.Flag ?? "";
            rr++;
        }
        raw.SheetView.FreezeRows(1);
        if (rr > 2) raw.Range(1, 1, rr - 1, 9).SetAutoFilter();
        raw.Columns().AdjustToContents();

        // Sheet 3: suspicious records
        if (r.Data.Suspicious.Count > 0)
        {
            var sus = wb.AddWorksheet("Suspicious Records");
            Head(sus, 1, "EPF", "Name", "Date & time", "Original type", "Machine", "Serial", "Flag");
            var sr = 2;
            foreach (var p in r.Data.Suspicious)
            {
                sus.Cell(sr, 1).Value = p.Epf; sus.Cell(sr, 2).Value = p.Name ?? "";
                sus.Cell(sr, 3).Value = p.Raw.CheckTime.ToString("yyyy-MM-dd HH:mm:ss"); // text: year may be out of Excel's range
                sus.Cell(sr, 4).Value = p.Raw.CheckType ?? "";
                sus.Cell(sr, 5).Value = p.Raw.SensorId ?? ""; sus.Cell(sr, 6).Value = p.Raw.Sn ?? "";
                sus.Cell(sr, 7).Value = p.Flag ?? "";
                sr++;
            }
            sus.Columns().AdjustToContents();
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void Head(IXLWorksheet ws, int row, params string[] names)
    {
        for (var i = 0; i < names.Length; i++)
        {
            var c = ws.Cell(row, i + 1);
            c.Value = names[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.LightGray;
        }
    }

    // ---------- PDF ----------
    public byte[] ToPdf(ReportResult r, bool allDates, bool raw)
    {
        QuestPDF.Settings.License = LicenseType.Community; // free for organisations under USD 1M annual revenue; see QuestPDF licence

        var title = raw ? "Attendance Report - Raw Transactions" : "Attendance Report - Daily Summary";
        var sub = $"Period: {Period(r, allDates)}     Generated: {DateTime.Now:dd/MM/yyyy HH:mm}";

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(20);
            page.DefaultTextStyle(t => t.FontSize(8));

            page.Header().PaddingBottom(6).Column(col =>
            {
                col.Item().Text(title).FontSize(14).Bold();
                col.Item().Text(EmployeeLine(r)).SemiBold();
                col.Item().Text(sub).FontColor(Colors.Grey.Darken1);
                col.Item().Text($"Office hours {options.WorkStart:hh\\:mm} - {options.WorkEnd:hh\\:mm}. IN/OUT is calculated by punch order; punches within {options.DuplicateThresholdSeconds}s are flagged as duplicates.")
                    .FontSize(7).FontColor(Colors.Grey.Darken1);
            });

            page.Content().Column(col =>
            {
                col.Item().Table(t =>
                {
                    if (raw)
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(50); c.RelativeColumn(3); c.ConstantColumn(110); c.ConstantColumn(60);
                            c.ConstantColumn(55); c.ConstantColumn(50); c.RelativeColumn(2); c.RelativeColumn(3);
                        });
                        t.Header(h =>
                        {
                            foreach (var n in new[] { "EPF", "Name", "Date & time", "Calculated", "Orig. type", "Machine", "Serial", "Flag" })
                                h.Cell().Element(HeadCell).Text(n).Bold();
                        });
                        foreach (var p in RawRows(r))
                        {
                            t.Cell().Element(BodyCell).Text(p.Epf);
                            t.Cell().Element(BodyCell).Text(p.Name ?? "");
                            t.Cell().Element(BodyCell).Text(p.Raw.CheckTime.ToString("yyyy-MM-dd HH:mm:ss"));
                            t.Cell().Element(BodyCell).Text(p.Role?.ToString().ToUpper() ?? "");
                            t.Cell().Element(BodyCell).Text(p.Raw.CheckType ?? "");
                            t.Cell().Element(BodyCell).Text(p.Raw.SensorId ?? "");
                            t.Cell().Element(BodyCell).Text(p.Raw.Sn ?? "");
                            t.Cell().Element(BodyCell).Text(p.Flag ?? "");
                        }
                    }
                    else
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(42); c.RelativeColumn(2.2f); c.ConstantColumn(55); c.ConstantColumn(28);
                            c.ConstantColumn(38); c.ConstantColumn(42); c.ConstantColumn(38); c.ConstantColumn(38);
                            c.ConstantColumn(45); c.RelativeColumn(4); c.ConstantColumn(58);
                        });
                        t.Header(h =>
                        {
                            foreach (var n in new[] { "EPF", "Name", "Date", "Day", "IN", "OUT", "Late", "Early", "Worked", "All punches", "Status" })
                                h.Cell().Element(HeadCell).Text(n).Bold();
                        });
                        foreach (var x in r.Data.Days)
                        {
                            t.Cell().Element(BodyCell).Text(x.Employee.Epf);
                            t.Cell().Element(BodyCell).Text(x.Employee.Name ?? "");
                            t.Cell().Element(BodyCell).Text(x.Date.ToString("dd/MM/yyyy"));
                            t.Cell().Element(BodyCell).Text(x.Date.ToString("ddd"));
                            t.Cell().Element(BodyCell).Text(Hm(x.FirstIn));
                            t.Cell().Element(BodyCell).Text(x.MissingOut ? "Missing" : Hm(x.LastOut));
                            t.Cell().Element(BodyCell).Text(x.LateMinutes > 0 ? $"{x.LateMinutes} min" : "");
                            t.Cell().Element(BodyCell).Text(x.EarlyLeaveMinutes > 0 ? $"{x.EarlyLeaveMinutes} min" : "");
                            t.Cell().Element(BodyCell).Text(Dur(x.WorkedMinutes));
                            t.Cell().Element(BodyCell).Text(PunchText(x)).FontSize(7);
                            var st = t.Cell().Element(BodyCell).Text(x.Status);
                            if (x.Status == "Missing OUT") st.FontColor(Colors.Red.Darken2).Bold();
                            else if (x.Status == "Late") st.FontColor(Colors.Orange.Darken3);
                        }
                    }
                });

                if (!raw && r.Data.Days.Count > 0)
                {
                    col.Item().PaddingTop(8).Text(
                        $"Days with punches: {r.Data.Days.Count(z => z.Status != "No Punch")}    " +
                        $"Days without punches: {r.Data.Days.Count(z => z.Status == "No Punch")}    " +
                        $"Late days: {r.Data.Days.Count(z => z.LateMinutes > 0)} ({r.Data.Days.Sum(z => z.LateMinutes)} min)    " +
                        $"Missing OUT: {r.Data.Days.Count(z => z.MissingOut)}    " +
                        $"Total worked: {Dur(r.Data.Days.Sum(z => z.WorkedMinutes))}").Bold();
                }
                if (r.Data.Suspicious.Count > 0)
                    col.Item().PaddingTop(4).Text($"Note: {r.Data.Suspicious.Count} record(s) with invalid timestamps were excluded (see the Excel export for details).")
                        .FontColor(Colors.Red.Darken2);
            });

            page.Footer().AlignCenter().Text(x =>
            {
                x.Span("Page "); x.CurrentPageNumber(); x.Span(" of "); x.TotalPages();
            });
        })).GeneratePdf();
    }

    private static IContainer HeadCell(IContainer c) =>
        c.Background(Colors.Grey.Lighten2).PaddingVertical(3).PaddingHorizontal(3);

    private static IContainer BodyCell(IContainer c) =>
        c.BorderBottom(0.25f).BorderColor(Colors.Grey.Lighten1).PaddingVertical(2).PaddingHorizontal(3);
}
