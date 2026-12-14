using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sqlite_web.Components.Models;

namespace sqlite_web.Services
{
    // سرویس مستقل و ایزوله مدیریت حسابداری، تسویه حقوق، مساعده‌ها، بدهی‌های پرسنل و اسناد قطعی ماهانه
    public class EmployeeFinancialService : BaseSecureService
    {
        // سازنده سرویس و ارسال وابستگی‌های زیرساختی به کلاس پایه امنیتی BaseSecureService
        public EmployeeFinancialService(
            IServiceScopeFactory scopeFactory,
            NotificationLogService notificationLogService,
            SystemErrorLoggerService errorLogger)
            : base(scopeFactory, notificationLogService, errorLogger)
        {
        }
        // مدل نگهداری اسنپ‌شات قفل‌شده هر تردد درون سند قطعی ماهانه
        public class ArchivedAttendanceLogSnapshot
        {
            public string ClockInText { get; set; } = string.Empty;
            public string ClockOutText { get; set; } = string.Empty;
            public string EntrySource { get; set; } = string.Empty;
        }
       

        // مدل جامع نگهداری وضعیت مالی، کل بدهی جاری و سند قطعی ماهانه یک کارمند
        public class EmployeeMonthFinancialOverview
        {
            public MonthlyTimesheetArchive? ExistingArchive { get; set; }
            public decimal CurrentTotalCompanyDebt { get; set; }
            public decimal MonthAdvancesTaken { get; set; }
            public decimal MonthDebtRepaid { get; set; }
            public decimal MonthSalaryPaid { get; set; }
            public List<EmployeeFinancialTransaction> MonthTransactions { get; set; } = new();
        }

        /// <summary>
        /// مجموعه متدهای واکشی وضعیت مالی کل، ریز تراکنش‌های ماه و ثبت یا ویرایش تک‌سند قطعی ماهانه و حقوق
        public async Task<EmployeeMonthFinancialOverview> GetEmployeeMonthFinancialOverviewAsync(
            int employeeId,
            int targetYear,
            int targetMonth,
            string calendarType)
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت جلوگیری از تداخل هم‌زمانی DbContext در Blazor
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var overview = new EmployeeMonthFinancialOverview();

            // جستجوی سند قطعی ثبت‌شده برای این کارمند در سال، ماه و تقویم انتخاب‌شده
            overview.ExistingArchive = await db.MonthlyTimesheetArchives
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                       && a.TargetYear == targetYear
                                       && a.TargetMonth == targetMonth
                                       && a.CalendarType == calendarType);

            // واکشی تمام تراکنش‌های مالی کارمند در کل سیستم جهت محاسبه دقیق بدهی کل (هرگز در ماه‌های دیگر صفر نمی‌شود)
            var allTransactions = await db.EmployeeFinancialTransactions
                .AsNoTracking()
                .Where(t => t.EmployeeId == employeeId)
                .OrderByDescending(t => t.TransactionDate)
                .ThenByDescending(t => t.Id)
                .ToListAsync();

            // فیلتر کردن تراکنش‌های مالی مربوط به همین سال و ماه انتخاب‌شده
            overview.MonthTransactions = allTransactions
                .Where(t => t.TargetYear == targetYear && t.TargetMonth == targetMonth)
                .ToList();

            // محاسبه جمع مساعده‌ها و وام‌های دریافتی کارمند در همین ماه انتخاب‌شده
            overview.MonthAdvancesTaken = overview.MonthTransactions
                .Where(t => t.TransactionType == FinancialTransactionType.AdvanceTaken || t.TransactionType == FinancialTransactionType.CompanyLoan)
                .Sum(t => t.Amount);

            // محاسبه جمع مبالغ کسرشده از حقوق یا بازپرداخت‌شده بابت بدهی در همین ماه
            overview.MonthDebtRepaid = overview.MonthTransactions
                .Where(t => t.TransactionType == FinancialTransactionType.DebtRepayment)
                .Sum(t => t.Amount);

            // محاسبه خالص حقوق پرداخت‌شده در همین ماه
            overview.MonthSalaryPaid = overview.MonthTransactions
                .Where(t => t.TransactionType == FinancialTransactionType.MonthlySalaryPaid)
                .Sum(t => t.Amount);

            // محاسبه مجموع کل مساعده‌ها و وام‌های دریافتی کارمند در کل سیستم
            decimal totalAllAdvances = allTransactions
                .Where(t => t.TransactionType == FinancialTransactionType.AdvanceTaken || t.TransactionType == FinancialTransactionType.CompanyLoan)
                .Sum(t => t.Amount);

            // محاسبه مجموع کل مبالغ تسویه‌شده یا کسرشده کارمند در کل سیستم
            decimal totalAllRepaid = allTransactions
                .Where(t => t.TransactionType == FinancialTransactionType.DebtRepayment)
                .Sum(t => t.Amount);

            // محاسبه کل بدهی قطعی و جاری کارمند به شرکت
            overview.CurrentTotalCompanyDebt = Math.Max(0m, totalAllAdvances - totalAllRepaid);

            return overview;
        }

         /// <summary>
        /// ثبت نهایی یا ویرایش تک‌سند قطعی کارکرد ماهانه و تسویه مالی همراه با قفل کردن ریز روزها و ریز ترددها در دیتابیس
        public async Task<bool> SaveOrUpdateMonthlyArchiveAndPayrollAsync(
            int employeeId,
            int targetYear,
            int targetMonth,
            string calendarType,
            PersonnelService.EmployeeMonthlySheetResult currentSheet,
            decimal approvedMonthSalary,
            decimal newAdvanceTaken,
            decimal debtDeductedThisMonth,
            string? note,
            int? adminId)
        {
            // اجرای ایمن تراکنش در اسکوپ ایزوله دیتابیس با راستی‌آزمایی مجوز EditEmployee در کلاس پایه
            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    // استخراج مجموع دقایق موظفی، اضافه کاری و کسورات از جدول ماهنامه
                    int regMins = currentSheet.Days.Sum(d => d.RegularMinutes);
                    int overMins = currentSheet.Days.Sum(d => d.OvertimeMinutes);
                    int dedMins = currentSheet.Days.Sum(d => d.LatePenaltyDeductedMinutes + d.UnpaidAbsenceDeductedMinutes);

                    // سریال‌سازی کامل ریز روزهای ماه همراه با دقایق دقیق، وضعیت تعطیلی، مرخصی و ریز ورود و خروج‌های هر روز
                    string snapshotJson = JsonSerializer.Serialize(currentSheet.Days.Select(d => new ArchivedDaySnapshot
                    {
                        RawDate = d.Date,
                        FormattedDate = d.FormattedDate,
                        DayName = d.DayName,
                        IsHoliday = d.IsHoliday,
                        StatusName = d.Status.ToString(),
                        DayStatusType = d.DayStatusType,
                        RegularMinutes = d.RegularMinutes,
                        OvertimeMinutes = d.OvertimeMinutes,
                        DeductionMinutes = d.LatePenaltyDeductedMinutes + d.UnpaidAbsenceDeductedMinutes,
                        RegularFormatted = d.RegularFormatted,
                        OvertimeFormatted = d.OvertimeFormatted,
                        LatePenaltyFormatted = d.LatePenaltyFormatted,
                        TotalFormatted = d.TotalFormatted,
                        AdminNote = d.AdminNote,
                        Logs = d.DayAttendances.Select(l => new ArchivedAttendanceLogSnapshot
                        {
                            ClockInText = l.ClockInTime?.ToString("HH:mm") ?? "-",
                            ClockOutText = l.ClockOutTime.HasValue ? l.ClockOutTime.Value.ToString("HH:mm") : "...",
                            EntrySource = l.EntrySource ?? "-"
                        }).ToList()
                    }));

                    // جستجوی سند قبلی برای همین کارمند در همین سال، ماه و تقویم جهت جلوگیری از ثبت چند سند
                    var archive = await db.MonthlyTimesheetArchives
                        .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                               && a.TargetYear == targetYear
                                               && a.TargetMonth == targetMonth
                                               && a.CalendarType == calendarType);

                    // ایجاد سند جدید در صورت نبود سابقه برای این ماه
                    if (archive == null)
                    {
                        archive = new MonthlyTimesheetArchive
                        {
                            EmployeeId = employeeId,
                            TargetYear = targetYear,
                            TargetMonth = targetMonth,
                            CalendarType = calendarType,
                            CreatedAt = DateTime.Now
                        };
                        db.MonthlyTimesheetArchives.Add(archive);
                    }

                    // به‌روزرسانی مقادیر کارکرد قفل‌شده، اسنپ‌شات ریز ترددها و یادداشت سند
                    archive.TotalRegularMinutes = regMins;
                    archive.TotalOvertimeMinutes = overMins;
                    archive.TotalDeductionMinutes = dedMins;
                    archive.WorkedDaysCount = currentSheet.WorkedDaysCount;
                    archive.ExpectedWorkingDaysCount = currentSheet.ExpectedWorkingDaysCount;
                    archive.AbsentDaysCount = currentSheet.AbsentDaysCount;
                    archive.FrozenDailySnapshotJson = snapshotJson;
                    archive.ArchiveNote = note;
                    archive.ApprovedByAdminId = actorAdmin.Id;
                    archive.UpdatedAt = DateTime.Now;

                    // ذخیره سند قطعی ماه در دیتابیس
                    await db.SaveChangesAsync();

                    // پاکسازی تراکنش‌های مالی قبلی متصل به همین سند هنگام ویرایش مجدد سند این ماه
                    var oldLinkedTransactions = await db.EmployeeFinancialTransactions
                        .Where(t => t.TimesheetArchiveId == archive.Id)
                        .ToListAsync();

                    if (oldLinkedTransactions.Any())
                    {
                        db.EmployeeFinancialTransactions.RemoveRange(oldLinkedTransactions);
                        await db.SaveChangesAsync();
                    }

                    // محاسبه بدهی کل کارمند از سایر اسناد و تراکنش‌های خارج از سند فعلی
                    var otherTransactions = await db.EmployeeFinancialTransactions
                        .Where(t => t.EmployeeId == employeeId && t.TimesheetArchiveId != archive.Id)
                        .ToListAsync();

                    decimal otherAdvances = otherTransactions
                        .Where(t => t.TransactionType == FinancialTransactionType.AdvanceTaken || t.TransactionType == FinancialTransactionType.CompanyLoan)
                        .Sum(t => t.Amount);

                    decimal otherRepayments = otherTransactions
                        .Where(t => t.TransactionType == FinancialTransactionType.DebtRepayment)
                        .Sum(t => t.Amount);

                    decimal runningDebt = Math.Max(0m, otherAdvances - otherRepayments);

                    // ۱. ثبت مساعده جدید دریافتی در همین ماه
                    if (newAdvanceTaken > 0)
                    {
                        runningDebt += newAdvanceTaken;
                        db.EmployeeFinancialTransactions.Add(new EmployeeFinancialTransaction
                        {
                            EmployeeId = employeeId,
                            TimesheetArchiveId = archive.Id,
                            TargetYear = targetYear,
                            TargetMonth = targetMonth,
                            TransactionType = FinancialTransactionType.AdvanceTaken,
                            Amount = newAdvanceTaken,
                            RemainingDebtAfter = runningDebt,
                            Description = note,
                            CreatedByAdminId = actorAdmin.Id,
                            TransactionDate = DateTime.Now
                        });
                    }

                    // ۲. ثبت مبلغ کسرشده از حقوق بابت تسویه بدهی یا مساعده در همین ماه
                    if (debtDeductedThisMonth > 0)
                    {
                        runningDebt = Math.Max(0m, runningDebt - debtDeductedThisMonth);
                        db.EmployeeFinancialTransactions.Add(new EmployeeFinancialTransaction
                        {
                            EmployeeId = employeeId,
                            TimesheetArchiveId = archive.Id,
                            TargetYear = targetYear,
                            TargetMonth = targetMonth,
                            TransactionType = FinancialTransactionType.DebtRepayment,
                            Amount = debtDeductedThisMonth,
                            RemainingDebtAfter = runningDebt,
                            Description = note,
                            CreatedByAdminId = actorAdmin.Id,
                            TransactionDate = DateTime.Now
                        });
                    }

                    // ۳. ثبت خالص حقوق پرداخت‌شده به کارمند در این ماه
                    decimal netSalaryPaid = Math.Max(0m, approvedMonthSalary - debtDeductedThisMonth);
                    if (approvedMonthSalary > 0 || netSalaryPaid > 0)
                    {
                        db.EmployeeFinancialTransactions.Add(new EmployeeFinancialTransaction
                        {
                            EmployeeId = employeeId,
                            TimesheetArchiveId = archive.Id,
                            TargetYear = targetYear,
                            TargetMonth = targetMonth,
                            TransactionType = FinancialTransactionType.MonthlySalaryPaid,
                            Amount = netSalaryPaid,
                            RemainingDebtAfter = runningDebt,
                            Description = note,
                            CreatedByAdminId = actorAdmin.Id,
                            TransactionDate = DateTime.Now
                        });
                    }

                    // ذخیره نهایی تمام تراکنش‌های مالی در بانک اطلاعاتی
                    await db.SaveChangesAsync();

                    // ثبت رویداد صدور یا ویرایش سند قطعی ماهانه در تاریخچه اعلانات مدیریتی
                    var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId);
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{emp?.FullName ?? "-"}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{actorAdmin.Username}»</span>";

                    await LogNotificationAsync(
                        category: "Timesheet",
                        subCategory: "MonthlyArchiveSaved",
                        messageKey: "PCal_Notif_MonthlyArchived",
                        args: new object[] { targetYear, targetMonth.ToString("D2"), coloredEmp, coloredAdmin },
                        notificationType: "Success",
                        actorAdmin: actorAdmin,
                        targetEmployee: emp
                    );

                    return true;
                },
                sourceLocation: "EmployeeFinancialService.SaveOrUpdateMonthlyArchiveAndPayrollAsync");

            return authorized && success;
        }
        /// ثبت نهایی یا ویرایش تک‌سند قطعی کارکرد ماهانه و تسویه مالی همراه با قفل کردن ریز روزها و ریز ترددها در دیتابیس
        /// </summary>

      


        // افزودن تاریخ میلادی خام و دقایق اضافه کاری به اسنپ‌شات روز جهت نمایش نشانگر اضافه کاری و عملیات ویرایش
        public class ArchivedDaySnapshot
        {
            public DateTime RawDate { get; set; }
            public string FormattedDate { get; set; } = string.Empty;
            public string DayName { get; set; } = string.Empty;
            public bool IsHoliday { get; set; }
            public string StatusName { get; set; } = string.Empty;
            public string DayStatusType { get; set; } = "Normal";
            public int RegularMinutes { get; set; }
            public int OvertimeMinutes { get; set; }
            public int DeductionMinutes { get; set; }
            public string RegularFormatted { get; set; } = "00:00";
            public string OvertimeFormatted { get; set; } = "00:00";
            public string LatePenaltyFormatted { get; set; } = "-";
            public string TotalFormatted { get; set; } = "00:00";
            public string? AdminNote { get; set; }
            public List<ArchivedAttendanceLogSnapshot> Logs { get; set; } = new();
        }
        // به‌روزرسانی مستقیم جدول روزها و ریز ترددهای قفل‌شده درون سند قطعی ماهانه همراه با ثبت اعلان در تاریخچه
        public async Task<bool> UpdateArchivedDaysSnapshotAsync(
            int archiveId,
            List<ArchivedDaySnapshot> updatedDays,
            int? adminId)
        {
            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    var archive = await db.MonthlyTimesheetArchives.FirstOrDefaultAsync(a => a.Id == archiveId);
                    if (archive == null) return false;

                    archive.TotalRegularMinutes = updatedDays.Sum(d => d.RegularMinutes);
                    archive.TotalOvertimeMinutes = updatedDays.Sum(d => d.OvertimeMinutes);
                    archive.TotalDeductionMinutes = updatedDays.Sum(d => d.DeductionMinutes);
                    archive.WorkedDaysCount = updatedDays.Count(d => d.RegularMinutes > 0 || d.OvertimeMinutes > 0);
                    archive.AbsentDaysCount = updatedDays.Count(d => !d.IsHoliday && d.StatusName == "Absent");
                    archive.FrozenDailySnapshotJson = JsonSerializer.Serialize(updatedDays);
                    archive.ApprovedByAdminId = actorAdmin.Id;
                    archive.UpdatedAt = DateTime.Now;

                    await db.SaveChangesAsync();

                    // ثبت رویداد ویرایش روزهای سند قطعی در تاریخچه اعلانات مدیریتی
                    var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == archive.EmployeeId);
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{emp?.FullName ?? "-"}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{actorAdmin.Username}»</span>";

                    await LogNotificationAsync(
                        category: "Timesheet",
                        subCategory: "MonthlyArchiveEdited",
                        messageKey: "PCal_Notif_MonthlyArchived",
                        args: new object[] { archive.TargetYear, archive.TargetMonth.ToString("D2"), coloredEmp, coloredAdmin },
                        notificationType: "Warning",
                        actorAdmin: actorAdmin,
                        targetEmployee: emp
                    );

                    return true;
                },
                sourceLocation: "EmployeeFinancialService.UpdateArchivedDaysSnapshotAsync");

            return authorized && success;
        }
        /// مجموعه متدهای واکشی وضعیت مالی کل، صدور/ویرایش تک‌سند ماهانه و به‌روزرسانی جدول سند قفل‌شده
        /// </summary>
    }
}    
