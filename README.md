# Attendance Reporting System (Stage 2–6 starter)

ASP.NET Core Razor Pages (.NET 10) + Dapper + SQL Server (read-only).

## Run locally
1. Install the .NET 10 SDK.
2. In SSMS run `sql/01_create_readonly_login.sql` (change the password).
3. Edit `src/AttendanceReporting.Web/appsettings.json` -> ConnectionStrings:FingerMachine (password).
   For production keep the password out of the file (User Secrets / environment variable `ConnectionStrings__FingerMachine`).
4. From this folder:
       dotnet new sln -n AttendanceReporting
       dotnet sln add src/AttendanceReporting.Web tests/AttendanceReporting.Tests
       dotnet test
       dotnet run --project src/AttendanceReporting.Web
5. Open http://localhost:5000 (see console for port). Check http://localhost:<port>/diagnostics first: it shows the SQL Server version and login.

## Rules implemented (src/.../Services/AttendanceCalculator.cs)
- CHECKTYPE ignored for IN/OUT: punches alternate IN, OUT, IN, OUT per calendar day.
- Office 08:30–18:00; late = minutes after 08:30 on first IN.
- Punch within 60 s of the previous valid punch = possible duplicate: shown, flagged, not counted in the sequence.
- Odd number of valid punches = Missing OUT.
- Timestamps before 2010 or in the future are excluded and listed as suspicious. Nothing is modified in the database.
- All employees: date range required (max 93 days). One EPF: "All dates" allowed.

## Exports
Buttons on the report page call /export/excel and /export/pdf (same parameters). Excel has Daily Summary, Raw Transactions and Suspicious Records sheets.
PDF follows the selected report type (summary or raw), landscape A4 with page numbers.
QuestPDF Community licence is used (free for organisations under USD 1M annual revenue) - check it applies to your company.
/diagnostics now works only from the server itself.

## Not built yet
Login/roles, audit log, IIS deployment, department/location filters.

## Pages
- `/` Dashboard (KPIs, 14-day trend, status split, arrival histogram, department chart, most-late list, latest punches)
- `/Report` Attendance report (EPF / date range / all dates, summary or raw, Excel/PDF/Print, charts for a single employee)
- `/Employees` Employee directory with search and quick link to each report

Dashboard definitions: *Active employees* = employees with at least one valid punch in the 30 days up to the selected date;
*No punch* = active employees without a punch on the selected date (holidays/leave are not known to the system);
*No OUT yet* = odd number of valid punches that day. Results are cached for 60 seconds.
Charts, Bootstrap and icons load from jsDelivr; download them to wwwroot/lib if the PC has no internet access.
