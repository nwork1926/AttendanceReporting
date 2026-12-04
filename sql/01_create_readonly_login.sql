-- Run in SSMS as an administrator on 10.10.1.12. Compatible with older SQL Server versions.
USE [master];
CREATE LOGIN [attendance_report_ro] WITH PASSWORD = N'ChangeThisStrongPassword!1', CHECK_POLICY = ON;
GO
USE [FingerMachine];
CREATE USER [attendance_report_ro] FOR LOGIN [attendance_report_ro];
GRANT SELECT ON dbo.USERINFO    TO [attendance_report_ro];
GRANT SELECT ON dbo.CHECKINOUT  TO [attendance_report_ro];
GRANT SELECT ON dbo.DEPARTMENTS TO [attendance_report_ro];
GO
-- Optional: suggested index to speed up date-range reports (test on a copy first, it changes the ZKTeco database).
-- CREATE INDEX IX_CHECKINOUT_CHECKTIME ON dbo.CHECKINOUT (CHECKTIME) INCLUDE (USERID, CHECKTYPE, SENSORID, sn);
