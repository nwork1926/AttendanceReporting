using AttendanceReporting.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AttendanceReporting.Data;

/// <summary>Read-only access to the ZKTeco FingerMachine database. SELECT statements only; all values parameterised.</summary>
public class AttendanceRepository(IConfiguration config)
{
    private const int TimeoutSeconds = 120;
    private readonly string _cs = config.GetConnectionString("FingerMachine")
        ?? throw new InvalidOperationException("Connection string 'FingerMachine' is missing.");

    public async Task<ServerInfo> GetServerInfoAsync()
    {
        await using var con = new SqlConnection(_cs);
        return await con.QuerySingleAsync<ServerInfo>(@"
SELECT CAST(@@VERSION AS nvarchar(400)) AS Version,
       CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(50)) AS ProductVersion,
       DB_NAME() AS [Database],
       SYSTEM_USER AS Login");
    }

    public async Task<List<Employee>> GetEmployeesAsync(string? epf)
    {
        var sql = @"
SELECT U.USERID AS UserId,
       LTRIM(RTRIM(U.BADGENUMBER)) AS Epf,
       U.NAME AS Name,
       U.TITLE AS Title,
       D.DEPTNAME AS Department
FROM dbo.USERINFO U
LEFT JOIN dbo.DEPARTMENTS D ON D.DEPTID = U.DEFAULTDEPTID
WHERE LTRIM(RTRIM(U.BADGENUMBER)) <> ''";
        if (!string.IsNullOrWhiteSpace(epf)) sql += " AND LTRIM(RTRIM(U.BADGENUMBER)) = @Epf";

        await using var con = new SqlConnection(_cs);
        var rows = await con.QueryAsync<Employee>(
            new CommandDefinition(sql, new { Epf = epf?.Trim() }, commandTimeout: TimeoutSeconds));
        return rows.ToList();
    }

    /// <param name="from">Inclusive start; null = no lower bound.</param>
    /// <param name="toInclusive">Inclusive end date; converted to an exclusive next-day boundary. Null = no upper bound.</param>
    public async Task<List<RawPunch>> GetPunchesAsync(string? epf, DateTime? from, DateTime? toInclusive)
    {
        var sql = @"
SELECT C.ID AS Id, C.USERID AS UserId, C.CHECKTIME AS CheckTime, C.CHECKTYPE AS CheckType,
       C.VERIFYCODE AS VerifyCode, C.SENSORID AS SensorId, C.sn AS Sn
FROM dbo.CHECKINOUT C
INNER JOIN dbo.USERINFO U ON U.USERID = C.USERID
WHERE C.CHECKTIME IS NOT NULL
  AND LTRIM(RTRIM(U.BADGENUMBER)) <> ''";
        var p = new DynamicParameters();
        if (!string.IsNullOrWhiteSpace(epf)) { sql += " AND LTRIM(RTRIM(U.BADGENUMBER)) = @Epf"; p.Add("Epf", epf.Trim()); }
        if (from != null) { sql += " AND C.CHECKTIME >= @From"; p.Add("From", from.Value.Date); }
        if (toInclusive != null) { sql += " AND C.CHECKTIME < @ToExclusive"; p.Add("ToExclusive", toInclusive.Value.Date.AddDays(1)); }

        await using var con = new SqlConnection(_cs);
        var rows = await con.QueryAsync<RawPunch>(new CommandDefinition(sql, p, commandTimeout: TimeoutSeconds));
        return rows.ToList();
    }
}
