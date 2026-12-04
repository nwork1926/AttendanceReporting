namespace AttendanceReporting.Models;

public class TopLateRow
{
    public string Epf { get; set; } = "";
    public string? Name { get; set; }
    public string? Department { get; set; }
    public int LateDays { get; set; }
    public int TotalLateMinutes { get; set; }
    public int AvgLateMinutes { get; set; }
}

public class RecentPunchRow
{
    public string Epf { get; set; } = "";
    public string? Name { get; set; }
    public DateTime Time { get; set; }
    public string? Machine { get; set; }
}

public class DashboardData
{
    public DateTime Date { get; set; }
    public int ActiveEmployees { get; set; }
    public int Present { get; set; }
    public int Late { get; set; }
    public int Absent { get; set; }
    public int StillIn { get; set; }
    public string AvgArrival { get; set; } = "—";
    public int OnTimePct { get; set; }

    public List<string> TrendLabels { get; set; } = new();
    public List<int> TrendPresent { get; set; } = new();
    public List<int> TrendLate { get; set; } = new();

    public List<string> HistLabels { get; set; } = new();
    public List<int> HistCounts { get; set; } = new();

    public int StatusOnTime { get; set; }
    public int StatusLate { get; set; }
    public int StatusMissing { get; set; }

    public List<string> DeptLabels { get; set; } = new();
    public List<int> DeptPresent { get; set; } = new();
    public List<int> DeptActive { get; set; } = new();

    public List<TopLateRow> TopLate { get; set; } = new();
    public List<RecentPunchRow> Recent { get; set; } = new();
}
