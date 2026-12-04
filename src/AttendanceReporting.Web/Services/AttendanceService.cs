using AttendanceReporting.Data;
using AttendanceReporting.Models;

namespace AttendanceReporting.Services;

public class AttendanceService(AttendanceRepository repo, AttendanceCalculator calc, AttendanceOptions options)
{
    public async Task<ReportResult> RunAsync(ReportRequest req)
    {
        var res = new ReportResult();
        var epf = string.IsNullOrWhiteSpace(req.Epf) ? null : req.Epf.Trim();
        var all = epf == null;

        DateTime? from = null, to = null;
        if (!req.AllDates)
        {
            if (req.From == null || req.To == null) { res.Error = "Select a From and To date, or tick 'All dates'."; return res; }
            from = req.From.Value.Date; to = req.To.Value.Date;
            if (from > to) { res.Error = "'From' date must not be after 'To' date."; return res; }
        }
        if (all)
        {
            if (req.AllDates) { res.Error = "'All employees' needs a date range. 'All dates' is only available when an EPF number is entered."; return res; }
            if ((to!.Value - from!.Value).TotalDays + 1 > options.MaxAllEmployeeDays)
            { res.Error = $"For all employees, please select at most {options.MaxAllEmployeeDays} days."; return res; }
        }
        res.From = from; res.To = to;

        var employees = await repo.GetEmployeesAsync(epf);
        if (employees.Count == 0) { res.Error = epf == null ? "No employees found." : $"No employee found with EPF '{epf}'."; return res; }
        if (epf != null && employees.Count > 1)
            res.Warnings.Add($"EPF '{epf}' is assigned to {employees.Count} user records (USERID {string.Join(", ", employees.Select(e => e.UserId))}). Each is shown separately.");

        var punches = await repo.GetPunchesAsync(epf, from, to);
        res.EmployeeCount = employees.Count;
        res.Employees = employees;
        res.Data = calc.Calculate(employees, punches, from, to, includeNoPunchDays: !all, DateTime.Now);

        if (res.Data.Suspicious.Count > 0)
            res.Warnings.Add($"{res.Data.Suspicious.Count} punch record(s) with invalid timestamps were excluded from the calculations (see 'Suspicious records' below).");
        return res;
    }
}
