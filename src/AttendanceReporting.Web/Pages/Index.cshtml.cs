using AttendanceReporting.Models;
using AttendanceReporting.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AttendanceReporting.Pages;

public class IndexModel(DashboardService dashboard, ILogger<IndexModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)] public DateTime? Date { get; set; }
    public DashboardData Data { get; private set; } = new();
    public string? Error { get; private set; }

    public async Task OnGetAsync()
    {
        var d = (Date ?? DateTime.Today).Date;
        if (d > DateTime.Today) d = DateTime.Today;
        Date = d;
        try { Data = await dashboard.GetAsync(d); }
        catch (Exception ex)
        {
            logger.LogError(ex, "Dashboard failed");
            Error = "The dashboard could not be loaded. Check the database connection and try again.";
        }
    }
}
