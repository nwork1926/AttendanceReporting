namespace AttendanceReporting.Models;

public class AttendanceOptions
{
    public TimeSpan WorkStart { get; set; } = new(8, 30, 0);
    public TimeSpan WorkEnd { get; set; } = new(18, 0, 0);
    public int DuplicateThresholdSeconds { get; set; } = 60;
    public int MinValidYear { get; set; } = 2010;
    public int MaxAllEmployeeDays { get; set; } = 93;
    public int MaxScreenRows { get; set; } = 1000;
}

public class Employee
{
    public int UserId { get; set; }
    public string Epf { get; set; } = "";
    public string? Name { get; set; }
    public string? Title { get; set; }
    public string? Department { get; set; }
}

public class RawPunch
{
    public int? Id { get; set; }
    public int UserId { get; set; }
    public DateTime CheckTime { get; set; }
    public string? CheckType { get; set; }
    public int? VerifyCode { get; set; }
    public string? SensorId { get; set; }
    public string? Sn { get; set; }
}

public enum PunchRole { In, Out, Duplicate }

public class PunchResult
{
    public string Epf { get; set; } = "";
    public string? Name { get; set; }
    public RawPunch Raw { get; set; } = new();
    /// <summary>Null when the punch was excluded (invalid timestamp).</summary>
    public PunchRole? Role { get; set; }
    public string? Flag { get; set; }
}

public class DailyAttendance
{
    public Employee Employee { get; set; } = new();
    public DateTime Date { get; set; }
    public List<PunchResult> Punches { get; set; } = new();
    public DateTime? FirstIn { get; set; }
    public DateTime? LastOut { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public int WorkedMinutes { get; set; }
    public int DuplicateCount { get; set; }
    public bool MissingOut { get; set; }
    public string Status { get; set; } = "";
}

public class ServerInfo
{
    public string? Version { get; set; }
    public string? ProductVersion { get; set; }
    public string? Database { get; set; }
    public string? Login { get; set; }
}

public class ReportRequest
{
    public string? Epf { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool AllDates { get; set; }
}

public class AttendanceResult
{
    public List<DailyAttendance> Days { get; set; } = new();
    public List<PunchResult> Suspicious { get; set; } = new();
    public List<Employee> EmployeesWithoutRecords { get; set; } = new();
}

public class ReportResult
{
    public string? Error { get; set; }
    public List<string> Warnings { get; set; } = new();
    public int EmployeeCount { get; set; }
    public List<Employee> Employees { get; set; } = new();
    public AttendanceResult Data { get; set; } = new();
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}
