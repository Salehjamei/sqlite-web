using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sqlite_web.Components.Models;

namespace sqlite_web.Services
{
    // سرویس متمرکز مدیریت داده‌های پرسنل، درخت دسته‌بندی سه‌سطحی و متدهای فیلتر مشترک بین صفحات
    public class PersonnelService
    {
        private readonly IServiceScopeFactory _scopeFactory;

        public PersonnelService(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        // واکشی ایزوله لیست کامل دسته‌بندی‌های سه‌سطحی پرسنل از دیتابیس بدون تداخل DbContext
        public async Task<List<PersonnelCategory>> GetAllCategoriesAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.PersonelCategorys
                .Include(c => c.Parent)
                .AsNoTracking()
                .OrderBy(c => c.Level)
                .ThenBy(c => c.Title)
                .ToListAsync();
        }

        // استخراج لیست کتگوری‌های اصلی (سطح ۱) برای پر کردن اولین سلکتور
        public List<PersonnelCategory> GetMainCategories(IEnumerable<PersonnelCategory> allCategories)
        {
            return allCategories.Where(c => c.Level == 1).ToList();
        }

        // استخراج لیست کتگوری‌های فرزند اول (سطح ۲) متناسب با کتگوری اصلی انتخاب‌شده
        public List<PersonnelCategory> GetSub1Categories(IEnumerable<PersonnelCategory> allCategories, int mainCatId)
        {
            return allCategories
                .Where(c => c.Level == 2 && (mainCatId == 0 || c.ParentId == mainCatId))
                .ToList();
        }

        // استخراج لیست کتگوری‌های فرزند دوم (سطح ۳ - عنوان کاری) متناسب با فرزند اول انتخاب‌شده
        public List<PersonnelCategory> GetSub2Categories(IEnumerable<PersonnelCategory> allCategories, int sub1CatId)
        {
            return allCategories
                .Where(c => c.Level == 3 && (sub1CatId == 0 || c.ParentId == sub1CatId))
                .ToList();
        }

        // واکشی لیست پرسنل همراه با اطلاعات کامل دسته‌بندی‌های سه‌سطحی متصل به هر کارمند
        public async Task<List<Employee>> GetEmployeesAsync(bool onlyVisibleInKiosk = false)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var query = db.Employees
                .Include(e => e.MainCategory)
                .Include(e => e.SubCategory1)
                .Include(e => e.SubCategory2)
                .AsNoTracking()
                .AsQueryable();

            if (onlyVisibleInKiosk)
            {
                query = query.Where(e => !e.IsHiddenFromKiosk);
            }

            return await query.OrderBy(e => e.FullName).ToListAsync();
        }

        // واکشی ایزوله سوابق تردد پرسنل جهت نمایش وضعیت حضور در جداول کیوسک و پنل مدیریت
        public async Task<List<Attendance>> GetAllAttendancesAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.Attendances
                .AsNoTracking()
                .ToListAsync();
        }

        // متد مشترک فیلتر ترکیبی پرسنل بر اساس سلکتورهای دسته‌بندی سه‌سطحی و عبارت جستجو در تمام صفحات
        public IEnumerable<Employee> FilterEmployees(
            IEnumerable<Employee> sourceList,
            int mainCatId = 0,
            int sub1CatId = 0,
            int sub2CatId = 0,
            string? searchQuery = null)
        {
            var query = sourceList ?? Enumerable.Empty<Employee>();

            if (mainCatId > 0)
                query = query.Where(e => e.MainCategoryId == mainCatId);

            if (sub1CatId > 0)
                query = query.Where(e => e.SubCategory1Id == sub1CatId);

            if (sub2CatId > 0)
                query = query.Where(e => e.SubCategory2Id == sub2CatId);

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                var q = searchQuery.Trim();
                query = query.Where(e =>
                    (!string.IsNullOrEmpty(e.FullName) && e.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(e.PersonnelCode) && e.PersonnelCode.Contains(q, StringComparison.OrdinalIgnoreCase))
                );
            }

            return query.OrderBy(e => e.FullName);
        }

        // تولید رشته خوانای مسیر دسته‌بندی کارمند برای نمایش در ردیف جداول (مثلاً: کارخانه / تولید / اپراتور)
        public string FormatEmployeeCategoryPath(Employee emp)
        {
            var parts = new List<string>();
            if (emp.MainCategory != null) parts.Add(emp.MainCategory.Title);
            if (emp.SubCategory1 != null) parts.Add(emp.SubCategory1.Title);
            if (emp.SubCategory2 != null) parts.Add(emp.SubCategory2.Title);

            return parts.Any() ? string.Join(" / ", parts) : "-";
        }
        // بررسی تکراری نبودن کد ملی کارمند در دیتابیس
        public async Task<bool> IsPersonnelCodeDuplicateAsync(string code, int? excludeEmployeeId = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.Employees.AnyAsync(e =>
                e.PersonnelCode == code && (!excludeEmployeeId.HasValue || e.Id != excludeEmployeeId.Value));
        }

        // ثبت کارمند جدید یا ویرایش اطلاعات کارمند موجود همراه با ذخیره تاریخ شروع به کار (HireDate)
        public async Task<(Employee? SavedEmployee, bool VisibilityChanged)> SaveOrUpdateEmployeeAsync(
            int? editingId,
            string fullName,
            string? phone,
            string personnelCode,
            string? imagePath,
            bool isHiddenFromKiosk,
            int? mainCatId,
            int? sub1CatId,
            int? sub2CatId,
            int? createdByAdminId = null,
            DateTime? hireDate = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (editingId.HasValue)
            {
                var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == editingId.Value);
                if (emp == null) return (null, false);

                bool visibilityChanged = emp.IsHiddenFromKiosk != isHiddenFromKiosk;

                emp.FullName = fullName;
                emp.Phone = phone;
                emp.PersonnelCode = personnelCode;
                emp.ImagePath = imagePath;
                emp.IsHiddenFromKiosk = isHiddenFromKiosk;
                emp.MainCategoryId = mainCatId;
                emp.SubCategory1Id = sub1CatId;
                emp.SubCategory2Id = sub2CatId;

                if (hireDate.HasValue && hireDate.Value.Year > 1900)
                {
                    emp.HireDate = hireDate.Value.Date;
                }

                db.Employees.Update(emp);
                await db.SaveChangesAsync();
                return (emp, visibilityChanged);
            }
            else
            {
                var newEmp = new Employee
                {
                    FullName = fullName,
                    Phone = phone,
                    PersonnelCode = personnelCode,
                    ImagePath = imagePath,
                    IsHiddenFromKiosk = isHiddenFromKiosk,
                    MainCategoryId = mainCatId,
                    SubCategory1Id = sub1CatId,
                    SubCategory2Id = sub2CatId,
                    HireDate = (hireDate.HasValue && hireDate.Value.Year > 1900) ? hireDate.Value.Date : DateTime.Today,
                    CreatedByAdminId = createdByAdminId
                };

                db.Employees.Add(newEmp);
                await db.SaveChangesAsync();
                return (newEmp, false);
            }
        }
        // به‌روزرسانی مستقیم تاریخ شروع به کار پرسنل از داخل مودال پروفایل با کنترل اولین تردد
        public async Task<(bool Success, string? ConflictDateFormatted)> UpdateEmployeeHireDateAsync(
            int employeeId,
            DateTime newHireDate,
            sqlite_web.Components.Models.Calendar.PCalendar calManager)
        {
            var earliestAtt = await GetEarliestAttendanceDateAsync(employeeId);
            if (earliestAtt.HasValue && newHireDate.Date > earliestAtt.Value.Date)
            {
                return (false, calManager.GetDynamicFormattedDate(earliestAtt.Value));
            }

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId);
            if (emp == null) return (false, null);

            emp.HireDate = newHireDate.Date;
            db.Employees.Update(emp);
            await db.SaveChangesAsync();
            return (true, null);
        }

        public async Task<Employee?> GetEmployeeByIdAsync(int employeeId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.Employees
                .Include(e => e.MainCategory)
                .Include(e => e.SubCategory1)
                .Include(e => e.SubCategory2)
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == employeeId);
        }
        // حذف کامل پرونده کارمند و تمام سوابق تردد او از دیتابیس به صورت ایزوله
        public async Task<Employee?> DeleteEmployeeWithAttendancesAsync(int employeeId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId);
            if (emp == null) return null;

            var attendances = db.Attendances.Where(a => a.EmployeeId == employeeId);
            db.Attendances.RemoveRange(attendances);
            db.Employees.Remove(emp);
            await db.SaveChangesAsync();

            return emp;
        }

        // ثبت ورود جدید (از کیوسک یا سریع ادمین) با بررسی عدم وجود تردد باز قبلی
        public async Task<(bool Success, Attendance? Record)> RecordClockInAsync(
            int employeeId,
            DateTime clockInTime,
            string entrySource,
            string? coordinates,
            string? locationName,
            int? adminId = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            bool hasOpen = await db.Attendances.AnyAsync(a => a.EmployeeId == employeeId && a.ClockOutTime == null);
            if (hasOpen) return (false, null);

            var att = new Attendance
            {
                EmployeeId = employeeId,
                ClockInTime = clockInTime,
                CreationDate = clockInTime,
                EntrySource = entrySource,
                ClockInLocation = coordinates,
                LocationName = locationName,
                CreatedByAdminId = adminId
            };

            db.Attendances.Add(att);
            await db.SaveChangesAsync();
            return (true, att);
        }

        // ثبت خروج روی یک رکورد تردد باز (از کیوسک یا سریع ادمین)
        public async Task<Attendance?> RecordClockOutAsync(
            int attendanceId,
            DateTime clockOutTime,
            string? coordinates,
            int? adminId = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var att = await db.Attendances.FirstOrDefaultAsync(a => a.Id == attendanceId);
            if (att == null) return null;

            att.ClockOutTime = clockOutTime;
            att.ClockOutLocation = coordinates;
            if (adminId.HasValue)
            {
                att.LastModifiedByAdminId = adminId;
            }

            db.Attendances.Update(att);
            await db.SaveChangesAsync();
            return att;
        }

        // ثبت دستی یا ویرایش رکورد تردد در کارنامه همراه با ثبت تاریخچه تغییرات (Audit Log)
        public async Task<bool> SaveOrUpdateManualAttendanceAsync(
            int? editingAttendanceId,
            int employeeId,
            DateTime inTime,
            DateTime outTime,
            int? adminId,
            string adminUsername,
            string auditReason)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (editingAttendanceId.HasValue)
            {
                var att = await db.Attendances.FirstOrDefaultAsync(a => a.Id == editingAttendanceId.Value);
                if (att == null) return false;

                db.AttendanceEditLogs.Add(new AttendanceEditLog
                {
                    AttendanceId = att.Id,
                    AdminId = adminId ?? 0,
                    AdminUsername = adminUsername,
                    EditDate = DateTime.Now,
                    OldClockInTime = att.ClockInTime,
                    OldClockOutTime = att.ClockOutTime,
                    NewClockInTime = inTime,
                    NewClockOutTime = outTime,
                    Reason = auditReason
                });

                att.ClockInTime = inTime;
                att.ClockOutTime = outTime;
                att.LastModifiedByAdminId = adminId;

                db.Attendances.Update(att);
            }
            else
            {
                db.Attendances.Add(new Attendance
                {
                    EmployeeId = employeeId,
                    ClockInTime = inTime,
                    ClockOutTime = outTime,
                    CreationDate = DateTime.Now,
                    EntrySource = "AdminManual",
                    CreatedByAdminId = adminId,
                    LastModifiedByAdminId = adminId
                });
            }

            await db.SaveChangesAsync();
            return true;
        }

        // حذف تکی یک رکورد تردد از کارنامه پرسنل
        public async Task<Attendance?> DeleteAttendanceRecordAsync(int attendanceId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var att = await db.Attendances.FirstOrDefaultAsync(a => a.Id == attendanceId);
            if (att == null) return null;

            db.Attendances.Remove(att);
            await db.SaveChangesAsync();
            return att;
        }
        // مدل نگهداری نتایج محاسبات کارکرد ماهانه و روزهای کاری پرسنل
        public class WorkReportSummary
        {
            public string RegularHours { get; set; } = "00:00";
            public string OvertimeHours { get; set; } = "00:00";
            public string TotalCombinedHours { get; set; } = "00:00";
            public int WorkedDays { get; set; } = 0;
            public int ExpectedWorkingDaysInMonth { get; set; } = 0;
        }

        // محاسبه جامع ساعات موظفی، اضافه کاری، جمع کل و روزهای کاری ماه بر اساس تقویم و قوانین سرور
        public WorkReportSummary CalculateEmployeeReportSummary(
            IEnumerable<Attendance> allAttendances,
            int employeeId,
            string selectedMonthFilter,
            string calendarType,
            sqlite_web.Components.Models.Admin.WorkSettings? settings)
        {
            // واکشی تمام رکوردهای تردد دارای تاریخ ورود معتبر برای کارمند انتخاب‌شده
            var allRecords = allAttendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue)
                .ToList();

            List<Attendance> monthlyRecords = new();
            int expectedWorkingDays = 0;

            // استخراج قوانین ساعت کاری، تعطیلات هفتگی و تعطیلات خاص از تنظیمات سرور
            string startTimeStr = settings?.RegularStartTime ?? "07:00";
            string endTimeStr = settings?.RegularEndTime ?? "17:30";
            string offDaysStr = settings?.OffDaysOfWeek ?? "Saturday,Sunday";
            int thresholdMinutes = settings?.DeficitThresholdMinutes ?? 15;
            bool isOvertimeEnabled = settings?.EnableOvertimeCalculation ?? true;

            TimeSpan regStart = TimeSpan.TryParse(startTimeStr, out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(endTimeStr, out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            double maxExpectedRegularMinutes = Math.Max(0, (regEnd - regStart).TotalMinutes);

            var offDaysList = offDaysStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(d => d.Trim())
                                        .ToList();

            var specialHolidayDates = (settings?.SpecialHolidays ?? string.Empty)
                                        .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(d => d.Trim())
                                        .ToHashSet();

            // فیلتر کردن رکوردها و شمارش روزهای غیرتعطیل در صورت انتخاب یک ماه مشخص
            if (!string.IsNullOrEmpty(selectedMonthFilter) && selectedMonthFilter != "ALL")
            {
                var parts = selectedMonthFilter.Split('-');
                int targetYear = int.Parse(parts[0]);
                int targetMonth = int.Parse(parts[1]);

                // جداسازی رکوردها و روزهای غیرتعطیل ماه در تقویم شمسی
                if (calendarType == "Persian")
                {
                    var pc = new System.Globalization.PersianCalendar();
                    monthlyRecords = allRecords.Where(a => pc.GetYear(a.ClockInTime!.Value) == targetYear
                        && pc.GetMonth(a.ClockInTime!.Value) == targetMonth).ToList();

                    int daysInMonth = pc.GetDaysInMonth(targetYear, targetMonth);
                    for (int day = 1; day <= daysInMonth; day++)
                    {
                        DateTime dt = pc.ToDateTime(targetYear, targetMonth, day, 12, 0, 0, 0);
                        if (!offDaysList.Contains(dt.DayOfWeek.ToString()) && !specialHolidayDates.Contains(dt.ToString("yyyy-MM-dd")))
                            expectedWorkingDays++;
                    }
                }
                // جداسازی رکوردها و روزهای غیرتعطیل ماه در تقویم هجری قمری
                else if (calendarType == "Hijri")
                {
                    var hc = new System.Globalization.HijriCalendar();
                    monthlyRecords = allRecords.Where(a => hc.GetYear(a.ClockInTime!.Value) == targetYear
                        && hc.GetMonth(a.ClockInTime!.Value) == targetMonth).ToList();

                    int daysInMonth = hc.GetDaysInMonth(targetYear, targetMonth);
                    for (int day = 1; day <= daysInMonth; day++)
                    {
                        DateTime dt = hc.ToDateTime(targetYear, targetMonth, day, 12, 0, 0, 0);
                        if (!offDaysList.Contains(dt.DayOfWeek.ToString()) && !specialHolidayDates.Contains(dt.ToString("yyyy-MM-dd")))
                            expectedWorkingDays++;
                    }
                }
                // جداسازی رکوردها و روزهای غیرتعطیل ماه در تقویم میلادی
                else
                {
                    monthlyRecords = allRecords.Where(a => a.ClockInTime!.Value.Year == targetYear
                        && a.ClockInTime!.Value.Month == targetMonth).ToList();

                    int daysInMonth = DateTime.DaysInMonth(targetYear, targetMonth);
                    for (int day = 1; day <= daysInMonth; day++)
                    {
                        DateTime dt = new DateTime(targetYear, targetMonth, day);
                        if (!offDaysList.Contains(dt.DayOfWeek.ToString()) && !specialHolidayDates.Contains(dt.ToString("yyyy-MM-dd")))
                            expectedWorkingDays++;
                    }
                }
            }
            else
            {
                // در حالت انتخاب همه ماه‌ها، تمام رکوردها لحاظ شده و کل روزهای ماه صفر می‌ماند تا فقط روزهای کارکرد نمایش داده شود
                monthlyRecords = allRecords;
                expectedWorkingDays = 0;
            }

            double totalRegularMinutes = 0;
            double totalOvertimeMinutes = 0;
            double totalDeficitMinutes = 0;
            var workedDates = new HashSet<DateTime>();

            // پیمایش رکوردهای انتخاب‌شده جهت محاسبه دقایق موظفی، اضافه کاری و کسری کار
            foreach (var rec in monthlyRecords)
            {
                DateTime clockIn = rec.ClockInTime!.Value;
                DateTime clockOut = rec.ClockOutTime ?? DateTime.Now;
                double totalDuration = (clockOut - clockIn).TotalMinutes;

                // نادیده گرفتن ردیف‌های با کارکرد صفر
                if (totalDuration <= 0)
                    continue;

                // ثبت تاریخ روز دارای کارکرد مفید
                workedDates.Add(clockIn.Date);

                // احتساب کل زمان کارکرد روزهای تعطیل هفتگی یا تعطیلات خاص تقویم به عنوان ۱۰۰٪ اضافه کاری
                bool isHoliday = offDaysList.Contains(clockIn.DayOfWeek.ToString()) || specialHolidayDates.Contains(clockIn.ToString("yyyy-MM-dd"));
                if (isHoliday)
                {
                    if (isOvertimeEnabled)
                    {
                        totalOvertimeMinutes += totalDuration;
                    }
                    continue;
                }

                DateTime regularStartThreshold = clockIn.Date.Add(regStart);
                DateTime regularEndThreshold = clockIn.Date.Add(regEnd);

                // محاسبه اضافه کاری پیش از شروع رسمی شیفت
                if (isOvertimeEnabled && clockIn < regularStartThreshold)
                {
                    var endOfEarlyOvertime = clockOut < regularStartThreshold ? clockOut : regularStartThreshold;
                    totalOvertimeMinutes += (endOfEarlyOvertime - clockIn).TotalMinutes;
                }

                // محاسبه کارکرد عادی در بازه مجاز ساعت موظفی
                DateTime effectiveIn = clockIn < regularStartThreshold ? regularStartThreshold : clockIn;
                DateTime effectiveOut = clockOut > regularEndThreshold ? regularEndThreshold : clockOut;
                double dayRegularMinutes = 0;
                if (effectiveIn < effectiveOut)
                {
                    dayRegularMinutes = (effectiveOut - effectiveIn).TotalMinutes;
                    totalRegularMinutes += dayRegularMinutes;
                }

                // محاسبه کسری کار برای روزهایی که کارکرد واقعی انجام شده است
                if (isOvertimeEnabled && rec.ClockOutTime.HasValue && dayRegularMinutes > 0 && dayRegularMinutes < maxExpectedRegularMinutes)
                {
                    totalDeficitMinutes += (maxExpectedRegularMinutes - dayRegularMinutes);
                }

                // محاسبه اضافه کاری پس از پایان رسمی شیفت
                if (isOvertimeEnabled && clockOut > regularEndThreshold)
                {
                    DateTime effectiveOvertimeStart = clockIn > regularEndThreshold ? clockIn : regularEndThreshold;
                    totalOvertimeMinutes += (clockOut - effectiveOvertimeStart).TotalMinutes;
                }
            }

            // اعمال تهاتر کسری کار از اضافه کاری در صورت فعال بودن اضافه کاری و رسیدن به آستانه
            if (isOvertimeEnabled && totalDeficitMinutes >= thresholdMinutes)
            {
                double compensation = Math.Min(totalOvertimeMinutes, totalDeficitMinutes);
                totalOvertimeMinutes -= compensation;
                totalRegularMinutes += compensation;
            }
            else if (!isOvertimeEnabled)
            {
                // صفر کردن کامل اضافه کاری در صورت غیرفعال بودن در تنظیمات
                totalOvertimeMinutes = 0;
            }

            // محاسبه جمع کل (مجموع ساعات موظفی و اضافه کاری)
            double combinedMinutes = totalRegularMinutes + totalOvertimeMinutes;

            // بازگرداندن خروجی نهایی قالب‌بندی‌شده به صفحه کارنامه
            return new WorkReportSummary
            {
                RegularHours = $"{(int)(totalRegularMinutes / 60):00}:{(int)(totalRegularMinutes % 60):00}",
                OvertimeHours = $"{(int)(totalOvertimeMinutes / 60):00}:{(int)(totalOvertimeMinutes % 60):00}",
                TotalCombinedHours = $"{(int)(combinedMinutes / 60):00}:{(int)(combinedMinutes % 60):00}",
                WorkedDays = workedDates.Count,
                ExpectedWorkingDaysInMonth = expectedWorkingDays
            };
        }
        // وضعیت روز در جدول ماهنامه جامع پرسنل
        public enum DailySheetStatus
        {
            Complete,       // کارکرد کامل موظفی (سبز)
            Incomplete,     // کارکرد ناقص موظفی (قرمز ملایم)
            Absent,         // غیبت تاییدنشده - بدون کسر خودکار (قرمز)
            Holiday,        // روز تعطیل هفتگی یا تعطیل خاص تقویم (زرد)
            ManualOverride, // اصلاح دستی ساعت توسط ادمین (آبی)
            PaidLeave,      // مرخصی با حقوق - بدون کسر (فیروزه‌ای)
            SickLeave,      // مرخصی استعلاجی پزشکی - بدون کسر (بنفش ملایم)
            UnpaidLeave     // مرخصی بدون حقوق - کسر معادل یک روز موظفی کامل (قرمز تیره)
        }

        // مدل نمایشی و محاسباتی هر ردیف روز در ماهنامه جامع
        public class MonthlyDaySheetItem
        {
            public DateTime Date { get; set; }
            public string FormattedDate { get; set; } = string.Empty;
            public string DayName { get; set; } = string.Empty;
            public bool IsHoliday { get; set; }
            public bool IsManuallyOverridden { get; set; }
            public string DayStatusType { get; set; } = "Normal";
            public DailySheetStatus Status { get; set; }

            // لیست تمام ورود و خروج‌های ثبت‌شده در همین روز
            public List<Attendance> DayAttendances { get; set; } = new();

            // دقایق محاسبه‌شده یا دستی ثبت‌شده
            public int RegularMinutes { get; set; }
            public int OvertimeMinutes { get; set; }
            public int LateArrivalMinutes { get; set; }
            public int LatePenaltyDeductedMinutes { get; set; }
            public int UnpaidAbsenceDeductedMinutes { get; set; }
            public string? AdminNote { get; set; }

            // خروجی‌های قالب‌بندی‌شده ساعت و دقیقه
            public string RegularFormatted => $"{RegularMinutes / 60:00}:{RegularMinutes % 60:00}";
            public string OvertimeFormatted => $"{OvertimeMinutes / 60:00}:{OvertimeMinutes % 60:00}";
            public string TotalFormatted => $"{(RegularMinutes + OvertimeMinutes) / 60:00}:{(RegularMinutes + OvertimeMinutes) % 60:00}";
            public string LatePenaltyFormatted => (LatePenaltyDeductedMinutes + UnpaidAbsenceDeductedMinutes) > 0
                ? $"{(LatePenaltyDeductedMinutes + UnpaidAbsenceDeductedMinutes) / 60:00}:{(LatePenaltyDeductedMinutes + UnpaidAbsenceDeductedMinutes) % 60:00}"
                : "-";
        }
        // مدل خروجی کل ماهنامه یک کارمند در ماه انتخاب‌شده
        public class EmployeeMonthlySheetResult
        {
            public List<MonthlyDaySheetItem> Days { get; set; } = new();
            public string TotalRegularHours { get; set; } = "00:00";
            public string TotalOvertimeHours { get; set; } = "00:00";
            public string TotalCombinedHours { get; set; } = "00:00";
            public string TotalLatePenaltyHours { get; set; } = "00:00";
            public int WorkedDaysCount { get; set; }
            public int ExpectedWorkingDaysCount { get; set; }
            public int AbsentDaysCount { get; set; }
        }
        // واکشی و محاسبه کامل ماهنامه یک کارمند برای یک سال و ماه مشخص همراه با مرخصی‌ها، اصلاحات دستی و قانون دقیق دیرکرد
        public async Task<EmployeeMonthlySheetResult> GetEmployeeMonthlySheetAsync(
            int employeeId,
            int targetYear,
            int targetMonth,
            sqlite_web.Components.Models.Calendar.PCalendar calManager,
            sqlite_web.Components.Models.Admin.WorkSettings? settings)
        {
            // ایجاد اسکوپ ایزوله دیتابیس جهت جلوگیری از تداخل هم‌زمانی DbContext در Blazor
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var result = new EmployeeMonthlySheetResult();

            // واکشی تمام رکوردهای تردد ثبت‌شده کارمند به ترتیب زمان ورود از دیتابیس
            var allEmpAttendances = await db.Attendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue)
                .OrderBy(a => a.ClockInTime)
                .ToListAsync();

            // واکشی تمام اصلاحات دستی و مرخصی‌های تاییدشده توسط ادمین برای این کارمند
            var manualOverrides = await db.DailyWorkSummaries
                .Where(d => d.EmployeeId == employeeId)
                .ToListAsync();

            // استخراج قوانین ساعت کاری، فرجه تاخیر ورود و روزهای تعطیل از تنظیمات سرور
            string startTimeStr = settings?.RegularStartTime ?? "07:00";
            string endTimeStr = settings?.RegularEndTime ?? "17:30";
            string offDaysStr = settings?.OffDaysOfWeek ?? "Saturday,Sunday";
            int lateGraceMinutes = settings?.DeficitThresholdMinutes ?? 15;
            bool isOvertimeEnabled = settings?.EnableOvertimeCalculation ?? true;

            // تبدیل ساعات شروع و پایان موظفی به TimeSpan و محاسبه سقف دقایق موظفی یک روز کامل (مثلاً ۱۰:۳۰ معادل ۶۳۰ دقیقه)
            TimeSpan regStart = TimeSpan.TryParse(startTimeStr, out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(endTimeStr, out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            int maxExpectedRegularMinutes = Math.Max(0, (int)(regEnd - regStart).TotalMinutes);

            // تبدیل لیست روزهای تعطیل هفتگی و روزهای تعطیل خاص تقویم به کالکشن‌های قابل جستجو
            var offDaysList = offDaysStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(d => d.Trim())
                                        .ToList();

            var specialHolidayDates = (settings?.SpecialHolidays ?? string.Empty)
                                        .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(d => d.Trim())
                                        .ToHashSet();

            // محاسبه تعداد روزهای واقعی ماه انتخاب‌شده بر اساس تقویم فعال (۲۸، ۲۹، ۳۰ یا ۳۱ روز)
            int daysInMonth = calManager.GetDaysInMonthDynamic(targetYear.ToString(), targetMonth.ToString("D2"));

            // متغیرهای تجمیعی دقایق کل ماه
            int sumRegularMinutes = 0;
            int sumOvertimeMinutes = 0;
            int sumTotalDeductionMinutes = 0;
            // پیمایش تک‌تک روزهای ماه از روز اول تا آخرین روز ماه
            for (int day = 1; day <= daysInMonth; day++)
            {
                // تبدیل تاریخ روز جاری در تقویم فعال به تاریخ میلادی استاندارد
                DateTime currentDayDate = calManager.ParseFormFieldsToDateTime(
                    targetYear.ToString(),
                    targetMonth.ToString("D2"),
                    day.ToString("D2"),
                    "12:00"
                ).Date;

                // بررسی تعطیل بودن روز (تعطیل هفتگی یا تعطیل خاص ثبت‌شده در تقویم)
                bool isHoliday = offDaysList.Contains(currentDayDate.DayOfWeek.ToString())
                                 || specialHolidayDates.Contains(currentDayDate.ToString("yyyy-MM-dd"));

                // افزایش شمارنده روزهای کاری موظفی ماه در صورت غیرتعطیل بودن روز
                if (!isHoliday) result.ExpectedWorkingDaysCount++;

                // استخراج تمام ترددهای ثبت‌شده کارمند در همین روز به ترتیب زمان ورود
                var dayLogs = allEmpAttendances
                    .Where(a => a.ClockInTime!.Value.Date == currentDayDate)
                    .OrderBy(a => a.ClockInTime)
                    .ToList();

                // بررسی وجود ثبت دستی یا تایید مرخصی توسط ادمین برای این تاریخ
                var savedOverride = manualOverrides.FirstOrDefault(m => m.WorkDate.Date == currentDayDate && m.IsManuallyOverridden);

                var dayItem = new MonthlyDaySheetItem
                {
                    Date = currentDayDate,
                    FormattedDate = calManager.GetDynamicFormattedDate(currentDayDate),
                    DayName = calManager.GetDynamicDayName(currentDayDate),
                    IsHoliday = isHoliday,
                    DayAttendances = dayLogs
                };

                // حالت اول: روز دارای ثبت دستی یا مرخصی تاییدشده توسط ادمین (همراه با حفظ اضافه کاری واقعی روز)
                if (savedOverride != null)
                {
                    dayItem.IsManuallyOverridden = true;
                    dayItem.DayStatusType = savedOverride.DayStatusType;
                    dayItem.AdminNote = savedOverride.AdminNote;

                    // محاسبه اضافه کاری واقعی روز در صورت وجود تردد خارج از شیفت (حتی اگر برای تایم موظفی مرخصی ثبت شده باشد)
                    int actualOvertimeMins = 0;
                    if (isOvertimeEnabled && dayLogs.Any())
                    {
                        double tempOver = 0;
                        foreach (var rec in dayLogs)
                        {
                            DateTime cIn = rec.ClockInTime!.Value;
                            DateTime cOut = rec.ClockOutTime ?? DateTime.Now;
                            double dur = (cOut - cIn).TotalMinutes;
                            if (dur <= 0) continue;

                            if (isHoliday) { tempOver += dur; continue; }

                            DateTime sStart = currentDayDate.Add(regStart);
                            DateTime sEnd = currentDayDate.Add(regEnd);
                            if (cIn < sStart) tempOver += ((cOut < sStart ? cOut : sStart) - cIn).TotalMinutes;
                            if (cOut > sEnd) tempOver += (cOut - (cIn > sEnd ? cIn : sEnd)).TotalMinutes;
                        }
                        actualOvertimeMins = (int)Math.Round(tempOver);
                    }
                    // مرخصی با حقوق: بدون کسر از ساعت کاری + حفظ اضافه کاری احتمالی
                    if (savedOverride.DayStatusType == "PaidLeave")
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = actualOvertimeMins;
                        dayItem.Status = DailySheetStatus.PaidLeave;
                        if (dayItem.OvertimeMinutes > 0) result.WorkedDaysCount++;
                    }
                    // مرخصی استعلاجی پزشکی: بدون کسر از ساعت کاری + حفظ اضافه کاری احتمالی
                    else if (savedOverride.DayStatusType == "SickLeave")
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = actualOvertimeMins;
                        dayItem.Status = DailySheetStatus.SickLeave;
                        if (dayItem.OvertimeMinutes > 0) result.WorkedDaysCount++;
                    }
                    // مرخصی بدون حقوق: کسر معادل یک روز موظفی کامل (مثلاً ۱۰:۳۰) + حفظ اضافه کاری احتمالی
                    else if (savedOverride.DayStatusType == "UnpaidLeave")
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = actualOvertimeMins;
                        dayItem.UnpaidAbsenceDeductedMinutes = maxExpectedRegularMinutes;
                        dayItem.Status = DailySheetStatus.UnpaidLeave;
                        result.AbsentDaysCount++;
                        if (dayItem.OvertimeMinutes > 0) result.WorkedDaysCount++;
                    }
                    // اصلاح دستی مستقیم ساعت موظفی و اضافه کاری نهایی روز توسط ادمین
                    else
                    {
                        dayItem.RegularMinutes = savedOverride.FinalRegularMinutes;
                        dayItem.OvertimeMinutes = isOvertimeEnabled ? savedOverride.FinalOvertimeMinutes : 0;
                        dayItem.Status = DailySheetStatus.ManualOverride;
                        if (dayItem.RegularMinutes > 0 || dayItem.OvertimeMinutes > 0)
                            result.WorkedDaysCount++;
                    }
                }
                // حالت دوم: محاسبه خودکار سیستم بر اساس ترددهای ثبت‌شده (غیبت تاییدنشده هیچ کسری خودکاری ندارد)
                else
                {
                    if (!dayLogs.Any())
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = 0;
                        dayItem.Status = isHoliday ? DailySheetStatus.Holiday : DailySheetStatus.Absent;
                        if (!isHoliday) result.AbsentDaysCount++;
                    }
                    else
                    {
                        double dayReg = 0;
                        double dayOver = 0;

                        // تفکیک دقایق کارکرد عادی و اضافه کاری برای تمامی ورود و خروج‌های روز
                        foreach (var rec in dayLogs)
                        {
                            DateTime cIn = rec.ClockInTime!.Value;
                            DateTime cOut = rec.ClockOutTime ?? DateTime.Now;
                            double duration = (cOut - cIn).TotalMinutes;
                            if (duration <= 0) continue;

                            if (isHoliday)
                            {
                                if (isOvertimeEnabled) dayOver += duration;
                                continue;
                            }

                            DateTime shiftStart = currentDayDate.Add(regStart);
                            DateTime shiftEnd = currentDayDate.Add(regEnd);

                            if (isOvertimeEnabled && cIn < shiftStart)
                            {
                                DateTime earlyEnd = cOut < shiftStart ? cOut : shiftStart;
                                dayOver += (earlyEnd - cIn).TotalMinutes;
                            }

                            DateTime effIn = cIn < shiftStart ? shiftStart : cIn;
                            DateTime effOut = cOut > shiftEnd ? shiftEnd : cOut;
                            if (effIn < effOut)
                            {
                                dayReg += (effOut - effIn).TotalMinutes;
                            }

                            if (isOvertimeEnabled && cOut > shiftEnd)
                            {
                                DateTime lateOverStart = cIn > shiftEnd ? cIn : shiftEnd;
                                dayOver += (cOut - lateOverStart).TotalMinutes;
                            }
                        }

                        dayItem.RegularMinutes = (int)Math.Round(dayReg);
                        dayItem.OvertimeMinutes = isOvertimeEnabled ? (int)Math.Round(dayOver) : 0;

                        // اگر روز غیرتعطیل باشد و کارمند هیچ حضوری در بازه موظفی نداشته باشد (فقط حضور اضافه کاری داشته باشد)
                        if (!isHoliday && dayItem.RegularMinutes == 0)
                        {
                            dayItem.Status = DailySheetStatus.Absent;
                            result.AbsentDaysCount++;
                            if (dayItem.OvertimeMinutes > 0) result.WorkedDaysCount++;
                        }
                        else
                        {
                            // محاسبه دیرکرد ورود فقط زمانی که کارمند در بازه موظفی حضور داشته باشد
                            if (!isHoliday)
                            {
                                DateTime shiftStart = currentDayDate.Add(regStart);
                                DateTime shiftEnd = currentDayDate.Add(regEnd);
                                var firstRegularLog = dayLogs.FirstOrDefault(l => (l.ClockOutTime ?? DateTime.Now) > shiftStart && l.ClockInTime!.Value < shiftEnd);

                                if (firstRegularLog != null && firstRegularLog.ClockInTime!.Value > shiftStart)
                                {
                                    int lateMins = (int)Math.Floor((firstRegularLog.ClockInTime!.Value - shiftStart).TotalMinutes);
                                    dayItem.LateArrivalMinutes = lateMins;

                                    if (lateMins > lateGraceMinutes)
                                    {
                                        dayItem.LatePenaltyDeductedMinutes = lateMins;
                                    }
                                }
                            }

                            if (dayItem.RegularMinutes > 0 || dayItem.OvertimeMinutes > 0)
                                result.WorkedDaysCount++;

                            if (isHoliday)
                                dayItem.Status = DailySheetStatus.Holiday;
                            else if (dayItem.RegularMinutes >= maxExpectedRegularMinutes && dayItem.LatePenaltyDeductedMinutes == 0)
                                dayItem.Status = DailySheetStatus.Complete;
                            else
                                dayItem.Status = DailySheetStatus.Incomplete;
                        }
                    }
                }
                // جمع زدن دقایق روز جاری در متغیرهای تجمیعی ماه
                sumRegularMinutes += dayItem.RegularMinutes;
                sumOvertimeMinutes += dayItem.OvertimeMinutes;
                sumTotalDeductionMinutes += (dayItem.LatePenaltyDeductedMinutes + dayItem.UnpaidAbsenceDeductedMinutes);
                result.Days.Add(dayItem);
            }

            // اعمال کسر مجموع جریمه دیرکرد و مرخصی بدون حقوق ماه: ابتدا از اضافه کاری و باقیمانده از ساعات موظفی کسر می‌شود
            if (sumTotalDeductionMinutes > 0)
            {
                int deductedFromOvertime = Math.Min(sumOvertimeMinutes, sumTotalDeductionMinutes);
                sumOvertimeMinutes -= deductedFromOvertime;

                int remainingPenalty = sumTotalDeductionMinutes - deductedFromOvertime;
                if (remainingPenalty > 0)
                {
                    sumRegularMinutes = Math.Max(0, sumRegularMinutes - remainingPenalty);
                }
            }

            // محاسبه جمع کل (مجموع ساعات موظفی و اضافه کاری نهایی ماه) و قالب‌بندی خروجی‌ها
            int combinedMins = sumRegularMinutes + sumOvertimeMinutes;
            result.TotalRegularHours = $"{sumRegularMinutes / 60:00}:{sumRegularMinutes % 60:00}";
            result.TotalOvertimeHours = $"{sumOvertimeMinutes / 60:00}:{sumOvertimeMinutes % 60:00}";
            result.TotalCombinedHours = $"{combinedMins / 60:00}:{combinedMins % 60:00}";
            result.TotalLatePenaltyHours = $"{sumTotalDeductionMinutes / 60:00}:{sumTotalDeductionMinutes % 60:00}";

            return result;
        }

        // ذخیره یا به‌روزرسانی دستی کارکرد نهایی و نوع وضعیت/مرخصی یک روز خاص در سرور (جهت چاپ و خروجی اکسل)
        public async Task<bool> SaveManualDailyOverrideAsync(
            int employeeId,
            DateTime workDate,
            int finalRegularMinutes,
            int finalOvertimeMinutes,
            string dayStatusType,
            string? adminNote,
            int? adminId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var targetDate = workDate.Date;
            var existing = await db.DailyWorkSummaries
                .FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.WorkDate == targetDate);

            if (existing == null)
            {
                existing = new DailyWorkSummary
                {
                    EmployeeId = employeeId,
                    WorkDate = targetDate
                };
                db.DailyWorkSummaries.Add(existing);
            }

            existing.FinalRegularMinutes = Math.Max(0, finalRegularMinutes);
            existing.FinalOvertimeMinutes = Math.Max(0, finalOvertimeMinutes);
            existing.DayStatusType = string.IsNullOrWhiteSpace(dayStatusType) ? "Normal" : dayStatusType;
            existing.IsManuallyOverridden = true;
            existing.AdminNote = adminNote;
            existing.ModifiedByAdminId = adminId;
            existing.UpdatedAt = DateTime.Now;

            await db.SaveChangesAsync();
            return true;
        }


        // بازنشانی یک روز به حالت محاسبه خودکار سیستم و حذف اصلاح دستی ادمین
        public async Task<bool> ResetManualDailyOverrideAsync(int employeeId, DateTime workDate)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var targetDate = workDate.Date;
            var existing = await db.DailyWorkSummaries
                .FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.WorkDate == targetDate);

            if (existing != null)
            {
                db.DailyWorkSummaries.Remove(existing);
                await db.SaveChangesAsync();
            }
            return true;
        }

        // ادغام چندین ورود و خروج یک روز به یک تردد واحد (از اولین ورود تا آخرین خروج)
        public async Task<bool> MergeDayAttendancesIntoSingleAsync(
            int employeeId,
            DateTime workDate,
            int? adminId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var targetDate = workDate.Date;
            var dayLogs = await db.Attendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue && a.ClockInTime.Value.Date == targetDate)
                .OrderBy(a => a.ClockInTime)
                .ToListAsync();

            if (dayLogs.Count <= 1) return false;

            DateTime earliestIn = dayLogs.First().ClockInTime!.Value;
            DateTime? latestOut = dayLogs
                .Where(l => l.ClockOutTime.HasValue)
                .OrderByDescending(l => l.ClockOutTime)
                .Select(l => l.ClockOutTime)
                .FirstOrDefault();

            var primaryLog = dayLogs.First();
            primaryLog.ClockInTime = earliestIn;
            primaryLog.ClockOutTime = latestOut;
            primaryLog.LastModifiedByAdminId = adminId;
            db.Attendances.Update(primaryLog);

            var extraLogs = dayLogs.Skip(1).ToList();
            db.Attendances.RemoveRange(extraLogs);

            await db.SaveChangesAsync();
            return true;
        }

        // واکشی تاریخ اولین تردد ثبت‌شده کارمند جهت کنترل اعتبار تاریخ شروع به کار
        public async Task<DateTime?> GetEarliestAttendanceDateAsync(int employeeId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.Attendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue)
                .OrderBy(a => a.ClockInTime)
                .Select(a => (DateTime?)a.ClockInTime!.Value.Date)
                .FirstOrDefaultAsync();
        }
        // واکشی تاریخ آخرین تردد ثبت‌شده کارمند (نزدیک‌ترین حضور به امروز) جهت باز کردن پیش‌فرض ماهنامه روی آن ماه
        public async Task<DateTime?> GetLatestAttendanceDateAsync(int employeeId)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.Attendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue)
                .OrderByDescending(a => a.ClockInTime)
                .Select(a => (DateTime?)a.ClockInTime!.Value.Date)
                .FirstOrDefaultAsync();
        }

    }
}
