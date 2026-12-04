using AttendanceReporting.Data;
using AttendanceReporting.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace AttendanceReporting.Pages;

public class EmployeesModel(AttendanceRepository repo, ILogger<EmployeesModel> logger) : PageModel
{
    public const int PageSize = 50;

    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public int PageNo { get; set; } = 1;

    public List<Employee> Items { get; private set; } = new();
    public int Total { get; private set; }
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
    public string? Error { get; private set; }

    public async Task OnGetAsync()
    {
        try
        {
            var all = await repo.GetEmployeesAsync(null);
            var q = Q?.Trim();
            IEnumerable<Employee> list = all;
            if (!string.IsNullOrEmpty(q))
                list = list.Where(e => e.Epf.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (e.Name ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (e.Department ?? "").Contains(q, StringComparison.OrdinalIgnoreCase));
            var sorted = list.OrderBy(e => int.TryParse(e.Epf, out var n) ? n : int.MaxValue).ThenBy(e => e.Epf).ToList();
            Total = sorted.Count;
            PageNo = Math.Clamp(PageNo, 1, Pages);
            Items = sorted.Skip((PageNo - 1) * PageSize).Take(PageSize).ToList();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Employee list failed");
            Error = "The employee list could not be loaded.";
        }
    }
}
