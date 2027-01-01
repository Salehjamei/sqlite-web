using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Admin;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace sqlite_web.Services
{
    // سرویس ایزوله مدیریت اسناد قطعی کارکرد ماهانه و تایید یا رد دستی اضافه‌کاری
    public class EmployeeFinancialService : BaseSecureService
    {
        // سازنده سرویس و ارسال وابستگی‌های زیرساختی به کلاس پایه امنیتی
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

        // مدل نگهداری اسنپ‌شات روزانه همراه با وضعیت تایید یا رد دستی اضافه‌کاری
        public class ArchivedDaySnapshot
        {
            public DateTime RawDate { get; set; }
            public string FormattedDate { get; set; } = string.Empty;
            public string DayName { get; set; } = string.Empty;
            public bool IsHoliday { get; set; }
            public string StatusName { get; set; } = string.Empty;
            public string DayStatusType { get; set; } = "Normal";
            public int RegularMinutes { get; set; }
            public int RawOvertimeMinutes { get; set; }
            public int OvertimeMinutes { get; set; }
            public string OvertimeApprovalStatus { get; set; } = "Pending";
            public int DeductionMinutes { get; set; }
            public string RegularFormatted { get; set; } = "00:00";
            public string RawOvertimeFormatted { get; set; } = "00:00";
            public string OvertimeFormatted { get; set; } = "00:00";
            public string LatePenaltyFormatted { get; set; } = "-";
            public string TotalFormatted { get; set; } = "00:00";
            public string? AdminNote { get; set; }
            public string? RecordedByAdminInfo { get; set; }
            // تفکیک دقایق کسر دیرکرد و کسر غیبت/مرخصی بدون حقوق در هر روز
            public int LateDeductionMinutes { get; set; }
            public int AbsenceDeductionMinutes { get; set; }

            public List<ArchivedAttendanceLogSnapshot> Logs { get; set; } = new();
        }

        // مدل نگهداری سند قطعی ماهانه واکشی‌شده برای یک کارمند
        public class EmployeeMonthArchiveOverview
        {
            public MonthlyTimesheetArchive? ExistingArchive { get; set; }
        }

        // واکشی سند قطعی ثبت‌شده برای کارمند در سال، ماه و تقویم انتخاب‌شده
        public async Task<EmployeeMonthArchiveOverview> GetEmployeeMonthArchiveOverviewAsync(
            int employeeId,
            int targetYear,
            int targetMonth,
            string calendarType)
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت جلوگیری از تداخل هم‌زمانی
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var overview = new EmployeeMonthArchiveOverview();

            // جستجوی سند قطعی ماهانه بر اساس شناسه کارمند، سال، ماه و نوع تقویم
            overview.ExistingArchive = await db.MonthlyTimesheetArchives
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                       && a.TargetYear == targetYear
                                       && a.TargetMonth == targetMonth
                                       && a.CalendarType == calendarType);

            return overview;
        }
        // ثبت نهایی یا به‌روزرسانی سند قطعی کارکرد ماهانه، قفل کردن ریز روزها و اعمال تهاتر آبشاری کسورات در دیتابیس
        public async Task<bool> SaveOrUpdateMonthlyArchiveOnlyAsync(
            int employeeId,
            int targetYear,
            int targetMonth,
            string calendarType,
            PersonnelService.EmployeeMonthlySheetResult currentSheet,
            string? note,
            int? adminId)
        {
            // اجرای ایمن تراکنش در اسکوپ ایزوله دیتابیس با راستی‌آزمایی مجوز ویرایش
            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    // واکشی قوانین ساعت کاری سرور جهت محاسبه دقیق سقف موظفی روز برای کسر غیبت
                    var settings = await db.Set<WorkSettings>().AsNoTracking().FirstOrDefaultAsync();
                    TimeSpan regStart = TimeSpan.TryParse(settings?.RegularStartTime ?? "07:00", out var s) ? s : TimeSpan.FromHours(7);
                    TimeSpan regEnd = TimeSpan.TryParse(settings?.RegularEndTime ?? "17:30", out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
                    int expectedDayMins = Math.Max(0, (int)(regEnd - regStart).TotalMinutes);

                    // جستجوی سند قبلی برای جلوگیری از ایجاد رکورد تکراری و حفظ وضعیت تایید/رد اضافه‌کاری‌های قبلی
                    var archive = await db.MonthlyTimesheetArchives
                        .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                               && a.TargetYear == targetYear
                                               && a.TargetMonth == targetMonth
                                               && a.CalendarType == calendarType);

                    // بازیابی اسنپ‌شات روزهای قبلی در صورت وجود سند قبلی
                    var previousDaysMap = new Dictionary<string, ArchivedDaySnapshot>();
                    if (archive != null && !string.IsNullOrWhiteSpace(archive.FrozenDailySnapshotJson))
                    {
                        try
                        {
                            var prevList = JsonSerializer.Deserialize<List<ArchivedDaySnapshot>>(archive.FrozenDailySnapshotJson) ?? new();
                            foreach (var item in prevList)
                            {
                                previousDaysMap[item.FormattedDate] = item;
                            }
                        }
                        catch { }
                    }

                    // تبدیل روزهای ماهنامه زنده به مدل اسنپ‌شات همراه با حفظ وضعیت تایید/رد اضافه‌کاری و تفکیک کسورات
                    var snapshotDays = currentSheet.Days.Select(d =>
                    {
                        previousDaysMap.TryGetValue(d.FormattedDate, out var prevDay);

                        // تعیین وضعیت تایید یا رد اضافه‌کاری روز با حفظ تصمیم قبلی مدیر در صورت عدم تغییر دقایق خام
                        string approvalStatus = d.OvertimeMinutes > 0 ? "Pending" : "None";
                        int approvedOvertimeMins = 0;

                        if (d.OvertimeMinutes > 0 && prevDay != null && prevDay.RawOvertimeMinutes == d.OvertimeMinutes)
                        {
                            if (prevDay.OvertimeApprovalStatus == "Approved")
                            {
                                approvalStatus = "Approved";
                                approvedOvertimeMins = d.OvertimeMinutes;
                            }
                            else if (prevDay.OvertimeApprovalStatus == "Rejected")
                            {
                                approvalStatus = "Rejected";
                                approvedOvertimeMins = 0;
                            }
                        }

                        // محاسبه مجزای کسر دیرکرد و کسر غیبت / مرخصی بدون حقوق روز
                        int lateDedMins = d.LatePenaltyDeductedMinutes;
                        int absenceDedMins = d.UnpaidAbsenceDeductedMinutes > 0
                            ? d.UnpaidAbsenceDeductedMinutes
                            : ((!d.IsHoliday && d.Status == PersonnelService.DailySheetStatus.Absent) ? expectedDayMins : 0);

                        int totalDayDeductionMins = lateDedMins + absenceDedMins;
                        int totalApprovedDayMins = d.RegularMinutes + approvedOvertimeMins;

                        return new ArchivedDaySnapshot
                        {
                            RawDate = d.Date,
                            FormattedDate = d.FormattedDate,
                            DayName = d.DayName,
                            IsHoliday = d.IsHoliday,
                            StatusName = d.Status.ToString(),
                            DayStatusType = d.DayStatusType,
                            RegularMinutes = d.RegularMinutes,
                            RawOvertimeMinutes = d.OvertimeMinutes,
                            OvertimeMinutes = approvedOvertimeMins,
                            OvertimeApprovalStatus = approvalStatus,
                            LateDeductionMinutes = lateDedMins,
                            AbsenceDeductionMinutes = absenceDedMins,
                            DeductionMinutes = totalDayDeductionMins,
                            RegularFormatted = d.RegularFormatted,
                            RawOvertimeFormatted = d.OvertimeFormatted,
                            OvertimeFormatted = $"{approvedOvertimeMins / 60:00}:{approvedOvertimeMins % 60:00}",
                            LatePenaltyFormatted = totalDayDeductionMins > 0
                                ? $"{totalDayDeductionMins / 60:00}:{totalDayDeductionMins % 60:00}"
                                : "-",
                            TotalFormatted = $"{totalApprovedDayMins / 60:00}:{totalApprovedDayMins % 60:00}",
                            AdminNote = d.AdminNote,
                            RecordedByAdminInfo = d.IsManuallyOverridden
                                ? (!string.IsNullOrWhiteSpace(prevDay?.RecordedByAdminInfo)
                                    ? prevDay.RecordedByAdminInfo
                                    : $"{actorAdmin.Username} ({DateTime.Now:HH:mm})")
                                : null,
                            Logs = d.DayAttendances.Select(l => new ArchivedAttendanceLogSnapshot
                            {
                                ClockInText = l.ClockInTime?.ToString("HH:mm") ?? "-",
                                ClockOutText = l.ClockOutTime.HasValue ? l.ClockOutTime.Value.ToString("HH:mm") : "...",
                                EntrySource = l.EntrySource ?? "-"
                            }).ToList()
                        };
                    }).ToList();

                    // محاسبه مجموع خام موظفی، اضافه‌کاری تاییدشده و کل کسورات (دیرکرد + غیبت)
                    int rawRegMins = snapshotDays.Sum(d => d.RegularMinutes);
                    int approvedOverMins = snapshotDays.Sum(d => d.OvertimeMinutes);
                    int totalDedMins = snapshotDays.Sum(d => d.DeductionMinutes);

                    // تهاتر آبشاری کسورات: ابتدا از اضافه‌کاری تاییدشده کسر شده و باقیمانده از ساعت موظفی (با امکان منفی شدن) کسر می‌شود
                    int dedFromOver = Math.Min(approvedOverMins, totalDedMins);
                    int finalOverMins = approvedOverMins - dedFromOver;
                    int remainingDed = totalDedMins - dedFromOver;
                    int finalRegMins = rawRegMins - remainingDed;

                    string snapshotJson = JsonSerializer.Serialize(snapshotDays);

                    // ایجاد رکورد سند جدید در صورت نبود سابقه قبلی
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

                    // به‌روزرسانی مقادیر کارکرد خالص قفل‌شده، اسنپ‌شات روزها و یادداشت مدیر
                    archive.TotalRegularMinutes = finalRegMins;
                    archive.TotalOvertimeMinutes = finalOverMins;
                    archive.TotalDeductionMinutes = totalDedMins;
                    archive.WorkedDaysCount = currentSheet.WorkedDaysCount;
                    archive.ExpectedWorkingDaysCount = currentSheet.ExpectedWorkingDaysCount;
                    archive.AbsentDaysCount = currentSheet.AbsentDaysCount;
                    archive.FrozenDailySnapshotJson = snapshotJson;
                    archive.ArchiveNote = note;
                    archive.ApprovedByAdminId = actorAdmin.Id;
                    archive.UpdatedAt = DateTime.Now;

                    await db.SaveChangesAsync();

                    // ثبت رویداد صدور سند قطعی ماهانه در تاریخچه اعلانات مدیریتی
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
                sourceLocation: "EmployeeFinancialService.SaveOrUpdateMonthlyArchiveOnlyAsync");

            return authorized && success;
        }


        // به‌روزرسانی مستقیم جدول روزها و وضعیت اضافه‌کاری درون سند قطعی همراه با تهاتر آبشاری کسورات و ثبت اعلان
        public async Task<bool> UpdateArchivedDaysSnapshotAsync(
            int archiveId,
            List<ArchivedDaySnapshot> updatedDays,
            int? adminId)
        {
            // اجرای ایمن عملیات با بررسی مجوز ویرایش در کلاس پایه
            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    var archive = await db.MonthlyTimesheetArchives.FirstOrDefaultAsync(a => a.Id == archiveId);
                    if (archive == null) return false;

                    // محاسبه مجموع دقایق خام موظفی، اضافه‌کاری تاییدشده و مجموع کسورات (دیرکرد + غیبت)
                    int rawRegMins = updatedDays.Sum(d => d.RegularMinutes);
                    int approvedOverMins = updatedDays.Sum(d => d.OvertimeMinutes);
                    int totalDedMins = updatedDays.Sum(d => d.DeductionMinutes);

                    // کسر مجموع دیرکرد و غیبت ابتدا از اضافه‌کاری تاییدشده و باقیمانده از ساعت موظفی (با پشتیبانی از منفی)
                    int dedFromOver = Math.Min(approvedOverMins, totalDedMins);
                    int finalOverMins = approvedOverMins - dedFromOver;
                    int remainingDed = totalDedMins - dedFromOver;
                    int finalRegMins = rawRegMins - remainingDed;

                    // ثبت ارقام خالص محاسبه‌شده و اسنپ‌شات روزهای به‌روزشده در سند قطعی
                    archive.TotalRegularMinutes = finalRegMins;
                    archive.TotalOvertimeMinutes = finalOverMins;
                    archive.TotalDeductionMinutes = totalDedMins;
                    archive.WorkedDaysCount = updatedDays.Count(d => d.RegularMinutes > 0 || d.OvertimeMinutes > 0);
                    archive.AbsentDaysCount = updatedDays.Count(d => !d.IsHoliday && d.StatusName == "Absent");
                    archive.FrozenDailySnapshotJson = JsonSerializer.Serialize(updatedDays);
                    archive.ApprovedByAdminId = actorAdmin.Id;
                    archive.UpdatedAt = DateTime.Now;

                    await db.SaveChangesAsync();

                    // ثبت رویداد ویرایش جدول سند قطعی در تاریخچه اعلانات مدیریتی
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

        // مدل نمایشی یک سند قطعی ثبت‌شده در جدول بایگانی اسناد
        public class FinalizedArchiveRowDto
        {
            public int ArchiveId { get; set; }
            public int EmployeeId { get; set; }
            public string EmployeeFullName { get; set; } = string.Empty;
            public string EmployeePersonnelCode { get; set; } = string.Empty;
            public string BranchPath { get; set; } = "-";
            public int? MainCategoryId { get; set; }
            public int TargetYear { get; set; }
            public int TargetMonth { get; set; }
            public string CalendarType { get; set; } = "Persian";
            public int TotalRegularMinutes { get; set; }
            public int TotalOvertimeMinutes { get; set; }
            public int TotalDeductionMinutes { get; set; }
            public int WorkedDaysCount { get; set; }
            public int ExpectedWorkingDaysCount { get; set; }
            public int? ApprovedByAdminId { get; set; }
            public string ApprovedByAdminUsername { get; set; } = "-";
            public string? ArchiveNote { get; set; }
            public DateTime UpdatedAt { get; set; }

            public string RegularFormatted => $"{TotalRegularMinutes / 60:00}:{TotalRegularMinutes % 60:00}";
            public string OvertimeFormatted => $"{TotalOvertimeMinutes / 60:00}:{TotalOvertimeMinutes % 60:00}";
            public string DeductionFormatted => TotalDeductionMinutes > 0 ? $"{TotalDeductionMinutes / 60:00}:{TotalDeductionMinutes % 60:00}" : "-";
        }

        // واکشی فهرست تمام اسناد قطعی ثبت‌شده همراه با نام کارمند، نام مدیر ثبت‌کننده و رعایت دسترسی شعبه
        public async Task<List<FinalizedArchiveRowDto>> GetAllFinalizedArchivesAsync(int? actorAdminId)
        {
            var (authorized, list) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.AnyAuthorizedAdmin,
                async (db, actorAdmin) =>
                {
                    var archives = await db.MonthlyTimesheetArchives
                        .Include(a => a.Employee)
                            .ThenInclude(e => e!.MainCategory)
                        .Include(a => a.Employee)
                            .ThenInclude(e => e!.SubCategory1)
                        .Include(a => a.Employee)
                            .ThenInclude(e => e!.SubCategory2)
                        .AsNoTracking()
                        .OrderByDescending(a => a.UpdatedAt)
                        .ToListAsync();

                    var adminsMap = await db.Admins
                        .AsNoTracking()
                        .ToDictionaryAsync(a => a.Id, a => a.Username);

                    var result = new List<FinalizedArchiveRowDto>();
                    foreach (var arch in archives)
                    {
                        if (arch.Employee == null) continue;

                        // اعمال محدودیت شعبه برای مدیران و سوپر ادمین‌های محدود به یک دسته اصلی
                        if (!CanAdminAccessBranch(actorAdmin, arch.Employee.MainCategoryId))
                            continue;

                        var parts = new List<string>();
                        if (arch.Employee.MainCategory != null) parts.Add(arch.Employee.MainCategory.Title);
                        if (arch.Employee.SubCategory1 != null) parts.Add(arch.Employee.SubCategory1.Title);
                        if (arch.Employee.SubCategory2 != null) parts.Add(arch.Employee.SubCategory2.Title);

                        string adminName = (arch.ApprovedByAdminId.HasValue && adminsMap.TryGetValue(arch.ApprovedByAdminId.Value, out var uName))
                            ? uName
                            : (arch.ApprovedByAdminId.HasValue ? $"Admin #{arch.ApprovedByAdminId.Value}" : "-");

                        result.Add(new FinalizedArchiveRowDto
                        {
                            ArchiveId = arch.Id,
                            EmployeeId = arch.EmployeeId,
                            EmployeeFullName = arch.Employee.FullName ?? "-",
                            EmployeePersonnelCode = arch.Employee.PersonnelCode ?? "-",
                            BranchPath = parts.Any() ? string.Join(" / ", parts) : "-",
                            MainCategoryId = arch.Employee.MainCategoryId,
                            TargetYear = arch.TargetYear,
                            TargetMonth = arch.TargetMonth,
                            CalendarType = string.IsNullOrWhiteSpace(arch.CalendarType) ? "Persian" : arch.CalendarType,
                            TotalRegularMinutes = arch.TotalRegularMinutes,
                            TotalOvertimeMinutes = arch.TotalOvertimeMinutes,
                            TotalDeductionMinutes = arch.TotalDeductionMinutes,
                            WorkedDaysCount = arch.WorkedDaysCount,
                            ExpectedWorkingDaysCount = arch.ExpectedWorkingDaysCount,
                            ApprovedByAdminId = arch.ApprovedByAdminId,
                            ApprovedByAdminUsername = adminName,
                            ArchiveNote = arch.ArchiveNote,
                            UpdatedAt = arch.UpdatedAt
                        });
                    }

                    return result;
                },
                sourceLocation: "EmployeeFinancialService.GetAllFinalizedArchivesAsync");

            return authorized && list != null ? list : new List<FinalizedArchiveRowDto>();
        }
        // جستجوی سند قطعی موجود برای کارمند در سال و ماه مشخص بدون وابستگی به تقویم فعلی شعبه
        public async Task<MonthlyTimesheetArchive?> FindExistingArchiveByYearMonthAsync(int employeeId, int targetYear, int targetMonth)
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت جلوگیری از تداخل هم‌زمانی DbContext در Blazor
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // واکشی سند ثبت‌شده برای کارمند در سال و ماه درخواستی با حفظ تقویم اولیه زمان صدور
            return await db.MonthlyTimesheetArchives
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                       && a.TargetYear == targetYear
                                       && a.TargetMonth == targetMonth);
        }

    }
}
