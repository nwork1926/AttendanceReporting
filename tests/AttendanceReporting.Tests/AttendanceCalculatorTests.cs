using AttendanceReporting.Models;
using AttendanceReporting.Services;
using Xunit;

namespace AttendanceReporting.Tests;

public class AttendanceCalculatorTests
{
    private static readonly Employee Emp = new() { UserId = 1, Epf = "4015", Name = "Test" };
    private readonly AttendanceCalculator _calc = new(new AttendanceOptions());
    private static readonly DateTime Day = new(2026, 11, 9);

    private static List<RawPunch> P(params string[] times) =>
        times.Select((t, i) => new RawPunch
        {
            Id = i + 1, UserId = 1, CheckType = "I",
            CheckTime = Day.Add(TimeSpan.Parse(t))
        }).ToList();

    [Fact]
    public void FirstPunchIsIn_SecondIsOut_IgnoringCheckType()
    {
        var d = _calc.BuildDay(Emp, Day, P("07:30:00", "17:01:00"));
        Assert.Equal(PunchRole.In, d.Punches[0].Role);
        Assert.Equal(PunchRole.Out, d.Punches[1].Role);
        Assert.Equal("Present", d.Status);
        Assert.False(d.MissingOut);
    }

    [Fact]
    public void ThirdPunchIsIn_AndLeavesMissingOut()
    {
        var d = _calc.BuildDay(Emp, Day, P("08:00:00", "12:30:00", "13:15:00"));
        Assert.Equal(PunchRole.In, d.Punches[2].Role);
        Assert.True(d.MissingOut);
        Assert.Equal("Missing OUT", d.Status);
        Assert.Equal(270, d.WorkedMinutes);
    }

    [Fact]
    public void LateMinutesCountedFrom0830()
    {
        var d = _calc.BuildDay(Emp, Day, P("08:45:10", "18:05:00"));
        Assert.Equal(15, d.LateMinutes);
        Assert.Equal("Late", d.Status);
    }

    [Fact]
    public void DuplicateWithin60Seconds_IsFlagged_AndDoesNotShiftSequence()
    {
        var d = _calc.BuildDay(Emp, Day, P("07:32:37", "07:32:41", "17:04:24"));
        Assert.Equal(PunchRole.Duplicate, d.Punches[1].Role);
        Assert.Equal(PunchRole.Out, d.Punches[2].Role);
        Assert.Equal(1, d.DuplicateCount);
        Assert.False(d.MissingOut);
    }

    [Fact]
    public void SinglePunch_IsInWithMissingOut()
    {
        var d = _calc.BuildDay(Emp, Day, P("08:20:00"));
        Assert.True(d.MissingOut);
        Assert.Null(d.LastOut);
    }

    [Fact]
    public void FutureAndAncientTimestamps_AreExcludedAndFlagged()
    {
        var punches = new List<RawPunch>
        {
            new() { Id = 1, UserId = 1, CheckTime = new DateTime(2133, 3, 13, 15, 51, 35) },
            new() { Id = 2, UserId = 1, CheckTime = new DateTime(2000, 1, 1) },
            new() { Id = 3, UserId = 1, CheckTime = Day.AddHours(8) }
        };
        var r = _calc.Calculate(new[] { Emp }, punches, null, null, true, new DateTime(2026, 12, 2));
        Assert.Equal(2, r.Suspicious.Count);
        Assert.Single(r.Days);
    }

    [Fact]
    public void IndividualReport_ListsDaysWithoutPunches()
    {
        var r = _calc.Calculate(new[] { Emp }, P("08:00:00", "17:00:00"),
            new DateTime(2026, 11, 8), new DateTime(2026, 11, 10), true, new DateTime(2026, 12, 2));
        Assert.Equal(3, r.Days.Count);
        Assert.Equal("No Punch", r.Days[0].Status);
    }
}
