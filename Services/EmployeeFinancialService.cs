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

        // ثبت نهایی یا ویرایش تک‌سند قطعی کارکرد ماهانه و تسویه مالی بدون ایجاد سند تکراری در دیتابیس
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

                    // سریال‌سازی ریز وضعیت روزهای ماه جهت مصون ماندن سند از تغییرات آینده قوانین
                    string snapshotJson = JsonSerializer.Serialize(currentSheet.Days.Select(d => new
                    {
                        d.FormattedDate,
                        d.DayName,
                        d.IsHoliday,
                        d.DayStatusType,
                        d.RegularFormatted,
                        d.OvertimeFormatted,
                        d.LatePenaltyFormatted,
                        d.TotalFormatted,
                        d.AdminNote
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

                    // به‌روزرسانی مقادیر کارکرد قفل‌شده و یادداشت سند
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
        /// مجموعه متدهای واکشی وضعیت مالی کل، ریز تراکنش‌های ماه و ثبت یا ویرایش تک‌سند قطعی ماهانه و حقوق
        /// </summary>
    }
}
