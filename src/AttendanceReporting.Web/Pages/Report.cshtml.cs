using AttendanceReporting.Models;
using AttendanceReporting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AttendanceReporting.Pages;

public class ReportModel(AttendanceService service, AttendanceOptions options) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Epf { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }
    [BindProperty(SupportsGet = true)] public bool AllDates { get; set; }
    [BindProperty(SupportsGet = true)] public string Mode { get; set; } = "summary";
    [BindProperty(SupportsGet = true)] public bool Run { get; set; }

    public ReportResult? Result { get; private set; }
    public AttendanceOptions Options => options;

    public async Task OnGetAsync()
    {
        if (!Run)
        {
            var today = DateTime.Today;
            From ??= new DateTime(today.Year, today.Month, 1);
            To ??= today;
            return;
        }
        Result = await service.RunAsync(new ReportRequest { Epf = Epf, From = From, To = To, AllDates = AllDates });
    }
}
