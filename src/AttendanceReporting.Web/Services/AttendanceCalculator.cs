using AttendanceReporting.Models;

namespace AttendanceReporting.Services;

/// <summary>
/// Pure business logic (no database access). Rules agreed with the client:
///  - CHECKTYPE is ignored for IN/OUT; the 1st valid punch of the day is IN, then OUT, IN, OUT...
///  - A punch within DuplicateThresholdSeconds of the previous valid punch is flagged Duplicate and
///    does NOT affect the IN/OUT sequence (it stays visible in reports).
///  - Punches with impossible timestamps (before MinValidYear or in the future) are excluded and flagged.
///  - Late minutes = first IN after WorkStart. Missing OUT when the valid punch count is odd.
/// </summary>
public class AttendanceCalculator(AttendanceOptions options)
{
    public AttendanceResult Calculate(
        IReadOnlyList<Employee> employees,
        IReadOnlyList<RawPunch> punches,
        DateTime? from,
        DateTime? to,
        bool includeNoPunchDays,
        DateTime now)
    {
        var result = new AttendanceResult();
        var empByUser = employees.GroupBy(e => e.UserId).ToDictionary(g => g.Key, g => g.First());

        var valid = new List<RawPunch>();
        foreach (var p in punches)
        {
            if (!empByUser.TryGetValue(p.UserId, out var emp)) continue;
            if (p.CheckTime.Year < options.MinValidYear || p.CheckTime > now.AddDays(1))
            {
                result.Suspicious.Add(new PunchResult
                {
                    Epf = emp.Epf, Name = emp.Name, Raw = p, Role = null,
                    Flag = "Invalid timestamp (excluded)"
                });
            }
            else valid.Add(p);
        }
        result.Suspicious = result.Suspicious.OrderBy(s => s.Epf).ThenBy(s => s.Raw.CheckTime).ToList();

        var byUser = valid.ToLookup(p => p.UserId);

        foreach (var emp in employees.OrderBy(e => e.Epf, StringComparer.OrdinalIgnoreCase))
        {
            var mine = byUser[emp.UserId].ToList();
            var byDate = mine.GroupBy(p => p.CheckTime.Date).ToDictionary(g => g.Key, g => g.ToList());

            if (byDate.Count == 0 && !includeNoPunchDays)
            {
                result.EmployeesWithoutRecords.Add(emp);
                continue;
            }

            IEnumerable<DateTime> dates = byDate.Keys;
            if (includeNoPunchDays)
            {
                DateTime? start = from?.Date;
                DateTime? end = to?.Date;
                if (byDate.Count > 0)
                {
                    start ??= byDate.Keys.Min();
                    end ??= byDate.Keys.Max();
                }
                if (start == null || end == null)
                {
                    result.EmployeesWithoutRecords.Add(emp);
                    continue;
                }
                if (end > now.Date) end = now.Date;
                var list = new List<DateTime>();
                for (var d = start.Value; d <= end.Value; d = d.AddDays(1)) list.Add(d);
                dates = list;
            }

            foreach (var date in dates.OrderBy(d => d))
            {
                byDate.TryGetValue(date, out var dayPunches);
                result.Days.Add(BuildDay(emp, date, dayPunches ?? new List<RawPunch>()));
            }
        }
        return result;
    }

    public DailyAttendance BuildDay(Employee emp, DateTime date, List<RawPunch> dayPunches)
    {
        var day = new DailyAttendance { Employee = emp, Date = date.Date };
        var sorted = dayPunches.OrderBy(p => p.CheckTime).ThenBy(p => p.Id ?? 0).ToList();

        DateTime? lastValid = null;
        var nextIsIn = true;
        foreach (var p in sorted)
        {
            var pr = new PunchResult { Epf = emp.Epf, Name = emp.Name, Raw = p };
            if (lastValid != null && (p.CheckTime - lastValid.Value).TotalSeconds <= options.DuplicateThresholdSeconds)
            {
                pr.Role = PunchRole.Duplicate;
                pr.Flag = $"Possible duplicate (within {options.DuplicateThresholdSeconds}s)";
                day.DuplicateCount++;
            }
            else
            {
                pr.Role = nextIsIn ? PunchRole.In : PunchRole.Out;
                nextIsIn = !nextIsIn;
                lastValid = p.CheckTime;
            }
            day.Punches.Add(pr);
        }

        var seq = day.Punches.Where(p => p.Role != PunchRole.Duplicate).ToList();
        if (seq.Count == 0)
        {
            day.Status = "No Punch";
            return day;
        }

        day.FirstIn = seq[0].Raw.CheckTime;
        var outs = seq.Where(p => p.Role == PunchRole.Out).ToList();
        day.LastOut = outs.Count > 0 ? outs[^1].Raw.CheckTime : null;
        day.MissingOut = seq.Count % 2 == 1;

        for (var i = 0; i + 1 < seq.Count; i += 2)
            day.WorkedMinutes += (int)(seq[i + 1].Raw.CheckTime - seq[i].Raw.CheckTime).TotalMinutes;

        var lateBy = day.FirstIn.Value.TimeOfDay - options.WorkStart;
        day.LateMinutes = lateBy > TimeSpan.Zero ? (int)lateBy.TotalMinutes : 0;

        if (!day.MissingOut && day.LastOut != null)
        {
            var early = options.WorkEnd - day.LastOut.Value.TimeOfDay;
            day.EarlyLeaveMinutes = early > TimeSpan.Zero ? (int)early.TotalMinutes : 0;
        }

        day.Status = day.MissingOut ? "Missing OUT" : day.LateMinutes > 0 ? "Late" : "Present";
        return day;
    }
}
