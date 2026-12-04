using AttendanceReporting.Data;
using AttendanceReporting.Models;
using AttendanceReporting.Services;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AttendanceOptions>(builder.Configuration.GetSection("Attendance"));
builder.Services.AddSingleton(sp =>
    sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AttendanceOptions>>().Value);
builder.Services.AddSingleton<AttendanceCalculator>();
builder.Services.AddSingleton<ReportExporter>();
builder.Services.AddScoped<AttendanceRepository>();
builder.Services.AddScoped<AttendanceService>();
builder.Services.AddMemoryCache();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddRazorPages();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}
app.UseStaticFiles();
app.UseRouting();

// Diagnostics: SQL Server version/login. Only reachable from the server itself.
app.MapGet("/diagnostics", async (HttpContext ctx, AttendanceRepository repo) =>
{
    var ip = ctx.Connection.RemoteIpAddress;
    if (ip == null || !System.Net.IPAddress.IsLoopback(ip)) return Results.NotFound();
    return Results.Ok(await repo.GetServerInfoAsync());
});

// Exports: /export/excel or /export/pdf with the same parameters as the report page.
app.MapGet("/export/{format}", async (
    string format,
    string? epf,
    [FromQuery(Name = "from")] DateTime? dateFrom,
    [FromQuery(Name = "to")] DateTime? dateTo,
    bool? allDates,
    string? mode,
    AttendanceService service,
    ReportExporter exporter) =>
{
    var isAll = allDates ?? false;
    var result = await service.RunAsync(new ReportRequest { Epf = epf, From = dateFrom, To = dateTo, AllDates = isAll });
    if (result.Error != null) return Results.BadRequest(result.Error);

    var who = string.IsNullOrWhiteSpace(epf) ? "AllEmployees" : epf.Trim();
    var period = isAll ? "AllDates" : $"{result.From:yyyyMMdd}-{result.To:yyyyMMdd}";
    var name = $"Attendance_{who}_{period}";

    return format.ToLowerInvariant() switch
    {
        "excel" => Results.File(exporter.ToExcel(result, isAll),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name + ".xlsx"),
        "pdf" => Results.File(exporter.ToPdf(result, isAll, raw: mode == "raw"), "application/pdf", name + ".pdf"),
        _ => Results.NotFound()
    };
});

app.MapRazorPages();
app.Run();

public partial class Program { }
