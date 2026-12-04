using AttendanceReporting.Data;
using AttendanceReporting.Models;
using Microsoft.Extensions.Caching.Memory;

namespace AttendanceReporting.Services;

/// <summary>Builds dashboard figures from the last 30 days of punches using the same attendance rules as the reports.</summary>
public class DashboardService(AttendanceRepository repo, AttendanceCalculator calc, IMemoryCache cache)
{
    public async Task<DashboardData> GetAsync(DateTime date)
    {
        date = date.Date;
        var data = await cache.GetOrCreateAsync($"dash:{date:yyyyMMdd}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60);
            return await BuildAsync(date);
        });
        return data!;
    }

    private async Task<DashboardData> BuildAsync(DateTime date)
    {
        var from = date.AddDays(-29);
        var employees = await repo.GetEmployeesAsync(null);
        var punches = await repo.GetPunchesAsync(null, from, date);
        var res = calc.Calculate(employees, punches, from, date, false, DateTime.Now);
        var days = res.Days;
        var empByUser = employees.GroupBy(e => e.UserId).ToDictionary(g => g.Key, g => g.First());

        var d = new DashboardData { Date = date };
        d.ActiveEmployees = days.Select(x => x.Employee.UserId).Distinct().Count();

        var today = days.Where(x => x.Date == date).ToList();
        d.Present = today.Count;
        d.Late = today.Count(x => x.LateMinutes > 0);
        d.StillIn = today.Count(x => x.MissingOut);
        d.Absent = Math.Max(0, d.ActiveEmployees - d.Present);
        d.OnTimePct = d.Present == 0 ? 0 : (int)Math.Round(100.0 * (d.Present - d.Late) / d.Present);
        var arrivals = today.Where(x => x.FirstIn != null).Select(x => x.FirstIn!.Value.TimeOfDay.TotalMinutes).ToList();
        if (arrivals.Count > 0)
        {
            var avg = TimeSpan.FromMinutes(arrivals.Average());
            d.AvgArrival = $"{(int)avg.TotalHours:00}:{avg.Minutes:00}";
        }

        // 14-day trend
        for (var i = 13; i >= 0; i--)
        {
            var day = date.AddDays(-i);
            var rows = days.Where(x => x.Date == day).ToList();
            d.TrendLabels.Add(day.ToString("dd MMM"));
            d.TrendPresent.Add(rows.Count);
            d.TrendLate.Add(rows.Count(x => x.LateMinutes > 0));
        }

        // status split (30 days)
        d.StatusMissing = days.Count(x => x.Status == "Missing OUT");
        d.StatusLate = days.Count(x => x.Status == "Late");
        d.StatusOnTime = days.Count(x => x.Status == "Present");

        // arrival histogram: 30-minute buckets 05:00-12:00 (earlier/later arrivals fall in the end buckets)
        const int buckets = 14;
        var counts = new int[buckets];
        foreach (var x in days.Where(z => z.FirstIn != null))
        {
            var mins = (x.FirstIn!.Value.TimeOfDay - TimeSpan.FromHours(5)).TotalMinutes;
            var idx = (int)Math.Floor(mins / 30);
            counts[Math.Clamp(idx, 0, buckets - 1)]++;
        }
        for (var i = 0; i < buckets; i++)
        {
            var start = TimeSpan.FromHours(5) + TimeSpan.FromMinutes(30 * i);
            d.HistLabels.Add($"{start:hh\\:mm}");
            d.HistCounts.Add(counts[i]);
        }

        // department view
        string Dept(Employee e) => string.IsNullOrWhiteSpace(e.Department) ? "Unassigned" : e.Department!.Trim();
        var activeByDept = days.GroupBy(x => x.Employee.UserId).Select(g => g.First().Employee)
            .GroupBy(Dept).Select(g => new { Dept = g.Key, Active = g.Count() })
            .OrderByDescending(g => g.Active).Take(10).ToList();
        var presentByDept = today.GroupBy(x => Dept(x.Employee)).ToDictionary(g => g.Key, g => g.Count());
        foreach (var a in activeByDept)
        {
            d.DeptLabels.Add(a.Dept);
            d.DeptActive.Add(a.Active);
            d.DeptPresent.Add(presentByDept.TryGetValue(a.Dept, out var c) ? c : 0);
        }

        // most late (30 days)
        d.TopLate = days.Where(x => x.LateMinutes > 0)
            .GroupBy(x => x.Employee.UserId)
            .Select(g =>
            {
                var e = g.First().Employee;
                var total = g.Sum(x => x.LateMinutes);
                return new TopLateRow
                {
                    Epf = e.Epf, Name = e.Name, Department = e.Department,
                    LateDays = g.Count(), TotalLateMinutes = total, AvgLateMinutes = total / g.Count()
                };
            })
            .OrderByDescending(r => r.TotalLateMinutes).Take(10).ToList();

        // latest punches on the selected date
        d.Recent = punches.Where(p => p.CheckTime.Date == date && empByUser.ContainsKey(p.UserId))
            .OrderByDescending(p => p.CheckTime).Take(12)
            .Select(p => new RecentPunchRow
            {
                Epf = empByUser[p.UserId].Epf, Name = empByUser[p.UserId].Name,
                Time = p.CheckTime, Machine = p.SensorId
            }).ToList();

        return d;
    }
}
