using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sqlite_web.Components.Models;

namespace sqlite_web.Services
{
    // سرویس متمرکز مدیریت داده‌های پرسنل، درخت دسته‌بندی سه‌سطحی، ترددها و ماهنامه جامع (با ارث‌بری امنیتی از BaseSecureService)
    public class PersonnelService : BaseSecureService
    {
        // سازنده سرویس و ارسال کارخانه ساخت اسکوپ دیتابیس به کلاس پایه امنیتی
        public PersonnelService(
            IServiceScopeFactory scopeFactory,
            NotificationLogService notificationLogService,
            SystemErrorLoggerService errorLogger)
            : base(scopeFactory, notificationLogService, errorLogger)
        {
        }

        // واکشی دسته‌بندی‌های سه‌سطحی با اعمال فیلتر خودکار شعبه اختصاصی مدیر در صورت وجود
        public async Task<List<PersonnelCategory>> GetAllCategoriesAsync(int? restrictedMainCategoryId = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var all = await db.PersonelCategorys
                .Include(c => c.Parent)
                .AsNoTracking()
                .OrderBy(c => c.Level)
                .ThenBy(c => c.Title)
                .ToListAsync();

            if (!restrictedMainCategoryId.HasValue)
                return all;

            int rootId = restrictedMainCategoryId.Value;
            var sub1Ids = all.Where(c => c.Level == 2 && c.ParentId == rootId).Select(c => c.Id).ToHashSet();

            return all.Where(c =>
                (c.Level == 1 && c.Id == rootId) ||
                (c.Level == 2 && c.ParentId == rootId) ||
                (c.Level == 3 && c.ParentId.HasValue && sub1Ids.Contains(c.ParentId.Value))
            ).ToList();
        }

        // استخراج لیست کتگوری‌های اصلی (سطح ۱) برای پر کردن اولین سلکتور
        public List<PersonnelCategory> GetMainCategories(IEnumerable<PersonnelCategory> allCategories)
        {
            // فیلتر کردن گره‌های ریشه که سطح آن‌ها برابر با ۱ است
            return allCategories.Where(c => c.Level == 1).ToList();
        }

        // استخراج لیست کتگوری‌های فرزند اول (سطح ۲) متناسب با کتگوری اصلی انتخاب‌شده
        public List<PersonnelCategory> GetSub1Categories(IEnumerable<PersonnelCategory> allCategories, int mainCatId)
        {
            // بازگرداندن زیرمجموعه‌های سطح ۲ متصل به شناسه کتگوری اصلی انتخاب‌شده
            return allCategories
                .Where(c => c.Level == 2 && (mainCatId == 0 || c.ParentId == mainCatId))
                .ToList();
        }

        // استخراج لیست کتگوری‌های فرزند دوم (سطح ۳ - عنوان کاری) متناسب با فرزند اول انتخاب‌شده
        public List<PersonnelCategory> GetSub2Categories(IEnumerable<PersonnelCategory> allCategories, int sub1CatId)
        {
            // بازگرداندن زیرمجموعه‌های سطح ۳ متصل به شناسه کتگوری فرزند اول
            return allCategories
                .Where(c => c.Level == 3 && (sub1CatId == 0 || c.ParentId == sub1CatId))
                .ToList();
        }


        // واکشی لیست پرسنل با اعمال محدوده دسته اصلی (شعبه) مدیر آنلاین
        public async Task<List<Employee>> GetEmployeesAsync(bool onlyVisibleInKiosk = false, int? restrictedMainCategoryId = null)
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
                query = query.Where(e => !e.IsHiddenFromKiosk);

            if (restrictedMainCategoryId.HasValue)
                query = query.Where(e => e.MainCategoryId == restrictedMainCategoryId.Value);

            return await query.OrderBy(e => e.FullName).ToListAsync();
        }

        // واکشی ایزوله سوابق تردد پرسنل جهت نمایش وضعیت حضور در جداول کیوسک و پنل مدیریت
        public async Task<List<Attendance>> GetAllAttendancesAsync()
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت خواندن سریع تمام رکوردهای ورود و خروج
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
            // شروع فیلتر روی لیست ورودی یا کالکشن خالی در صورت null بودن
            var query = sourceList ?? Enumerable.Empty<Employee>();

            // اعمال فیلتر دسته‌بندی سطح اول در صورت انتخاب
            if (mainCatId > 0)
                query = query.Where(e => e.MainCategoryId == mainCatId);

            // اعمال فیلتر دسته‌بندی سطح دوم در صورت انتخاب
            if (sub1CatId > 0)
                query = query.Where(e => e.SubCategory1Id == sub1CatId);

            // اعمال فیلتر دسته‌بندی سطح سوم در صورت انتخاب
            if (sub2CatId > 0)
                query = query.Where(e => e.SubCategory2Id == sub2CatId);

            // اعمال جستجوی متنی هم‌زمان روی نام و نام خانوادگی یا کد پرسنلی/ملی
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
            // جمع‌آوری عنوان‌های غیرخالی سطوح دسته‌بندی کارمند
            var parts = new List<string>();
            if (emp.MainCategory != null) parts.Add(emp.MainCategory.Title);
            if (emp.SubCategory1 != null) parts.Add(emp.SubCategory1.Title);
            if (emp.SubCategory2 != null) parts.Add(emp.SubCategory2.Title);

            // اتصال عنوان‌ها با جداکننده اسلش یا نمایش خط تیره در صورت نداشتن دسته‌بندی
            return parts.Any() ? string.Join(" / ", parts) : "-";
        }

        // بررسی تکراری نبودن کد ملی/پرسنلی کارمند در دیتابیس پیش از ذخیره
        public async Task<bool> IsPersonnelCodeDuplicateAsync(string code, int? excludeEmployeeId = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // جستجوی کد یکسان با نادیده گرفتن رکورد فعلی در حالت ویرایش
            return await db.Employees.AnyAsync(e =>
                e.PersonnelCode == code && (!excludeEmployeeId.HasValue || e.Id != excludeEmployeeId.Value));
        }

        // ثبت کارمند جدید یا ویرایش اطلاعات کارمند موجود همراه با کنترل مجوز و محدوده شعبه مدیر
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
            int? actorAdminId = null,
            DateTime? hireDate = null)
        {
            // تعیین نوع مجوز مورد نیاز بر اساس حالت ویرایش یا ثبت کارمند جدید
            var requiredPerm = editingId.HasValue ? AdminPermissionType.EditEmployee : AdminPermissionType.AddEmployee;

            // اجرای ایمن عملیات در اسکوپ دیتابیس پس از تایید هویت و سطح دسترسی ادمین در کلاس پایه
            var (authorized, result) = await ExecuteAuthorizedAsync(
                actorAdminId,
                requiredPerm,
                async (db, actorAdmin) =>
                {
                    // قفل کردن دسته اصلی کارمند روی شعبه اختصاصی در صورت محدود بودن مدیر به یک شعبه
                    int? enforcedMainCatId = actorAdmin.AssignedMainCategoryId.HasValue
                        ? actorAdmin.AssignedMainCategoryId.Value
                        : mainCatId;

                    // حالت اول: ویرایش اطلاعات کارمند موجود
                    if (editingId.HasValue)
                    {
                        var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == editingId.Value);
                        if (emp == null) return ((Employee?)null, false);

                        // جلوگیری از دسترسی مدیر شعبه به پرونده کارمندان سایر شعب
                        if (!CanAdminAccessBranch(actorAdmin, emp.MainCategoryId))
                            return ((Employee?)null, false);

                        // تشخیص تغییر وضعیت نمایش کارمند در کیوسک
                        bool visibilityChanged = emp.IsHiddenFromKiosk != isHiddenFromKiosk;

                        // به‌روزرسانی فیلدهای هویتی و دسته‌بندی کارمند
                        emp.FullName = fullName;
                        emp.Phone = phone;
                        emp.PersonnelCode = personnelCode;
                        emp.ImagePath = imagePath;
                        emp.IsHiddenFromKiosk = isHiddenFromKiosk;
                        emp.MainCategoryId = enforcedMainCatId;
                        emp.SubCategory1Id = sub1CatId;
                        emp.SubCategory2Id = sub2CatId;

                        // به‌روزرسانی تاریخ شروع به کار در صورت ارسال مقدار معتبر
                        if (hireDate.HasValue && hireDate.Value.Year > 1900)
                        {
                            emp.HireDate = hireDate.Value.Date;
                        }

                        db.Employees.Update(emp);
                        await db.SaveChangesAsync();

                        return ((Employee?)emp, visibilityChanged);
                    }
                    // حالت دوم: ایجاد پرونده کارمند جدید
                    else
                    {
                        var newEmp = new Employee
                        {
                            FullName = fullName,
                            Phone = phone,
                            PersonnelCode = personnelCode,
                            ImagePath = imagePath,
                            IsHiddenFromKiosk = isHiddenFromKiosk,
                            MainCategoryId = enforcedMainCatId,
                            SubCategory1Id = sub1CatId,
                            SubCategory2Id = sub2CatId,
                            HireDate = (hireDate.HasValue && hireDate.Value.Year > 1900) ? hireDate.Value.Date : DateTime.Today,
                            CreatedAt = DateTime.Now,
                            CreatedByAdminId = actorAdmin.Id
                        };

                        db.Employees.Add(newEmp);
                        await db.SaveChangesAsync();
                        return ((Employee?)newEmp, false);
                    }
                });

            return authorized ? result : (null, false);
        }


        // به‌روزرسانی مستقیم تاریخ شروع به کار پرسنل از مودال پروفایل همراه با کنترل اولین تردد و مجوز ویرایش
        public async Task<(bool Success, string? ConflictDateFormatted)> UpdateEmployeeHireDateAsync(
            int employeeId,
            DateTime newHireDate,
            sqlite_web.Components.Models.Calendar.PCalendar calManager,
            int? actorAdminId = null)
        {
            // بررسی اینکه تاریخ شروع به کار انتخاب‌شده از اولین تردد ثبت‌شده کارمند دیرتر نباشد
            var earliestAtt = await GetEarliestAttendanceDateAsync(employeeId);
            if (earliestAtt.HasValue && newHireDate.Date > earliestAtt.Value.Date)
            {
                return (false, calManager.GetDynamicFormattedDate(earliestAtt.Value));
            }

            // اجرای به‌روزرسانی تاریخ شروع به کار در دیتابیس با تایید مجوز EditEmployee
            var (authorized, updated) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.EditEmployee,
                async (db, _) =>
                {
                    var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId);
                    if (emp == null) return false;

                    emp.HireDate = newHireDate.Date;
                    db.Employees.Update(emp);
                    await db.SaveChangesAsync();
                    return true;
                });

            return (authorized && updated, null);
        }

        // واکشی اطلاعات کامل یک کارمند بر اساس شناسه جهت نمایش در مودال پروفایل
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

        // حذف کامل پرونده کارمند و تمام سوابق تردد او همراه با راستی‌آزمایی مجوز DeleteEmployee
        public async Task<Employee?> DeleteEmployeeWithAttendancesAsync(int employeeId, int? actorAdminId = null)
        {
            // بررسی مجوز حذف (DeleteEmployee) پیش از پاک کردن پرونده و ترددهای کارمند
            var (authorized, deletedEmp) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.DeleteEmployee,
                async (db, _) =>
                {
                    var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId);
                    if (emp == null) return null;

                    // حذف تمام ترددهای متصل به کارمند و سپس حذف خود پرونده کارمند
                    var attendances = db.Attendances.Where(a => a.EmployeeId == employeeId);
                    db.Attendances.RemoveRange(attendances);
                    db.Employees.Remove(emp);
                    await db.SaveChangesAsync();

                    return emp;
                });

            return authorized ? deletedEmp : null;
        }
        // ثبت ورود جدید (از کیوسک یا ثبت سریع ادمین) با بررسی عدم وجود تردد باز قبلی برای کارمند
        public async Task<(bool Success, Attendance? Record)> RecordClockInAsync(
            int employeeId,
            DateTime clockInTime,
            string entrySource,
            string? coordinates,
            string? locationName,
            int? adminId = null)
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت جلوگیری از تداخل تراکنش‌ها
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // جلوگیری از ثبت ورود تکراری در صورتی که کارمند هنوز خروج نزده باشد
            bool hasOpen = await db.Attendances.AnyAsync(a => a.EmployeeId == employeeId && a.ClockOutTime == null);
            if (hasOpen) return (false, null);

            // ساخت رکورد جدید ورود همراه با موقعیت مکانی و منبع ثبت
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

        // ثبت خروج روی یک رکورد تردد باز (از کیوسک یا ثبت سریع ادمین)
        public async Task<Attendance?> RecordClockOutAsync(
            int attendanceId,
            DateTime clockOutTime,
            string? coordinates,
            int? adminId = null)
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت واکشی و به‌روزرسانی رکورد تردد باز
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var att = await db.Attendances.FirstOrDefaultAsync(a => a.Id == attendanceId);
            if (att == null) return null;

            // ثبت زمان خروج، مختصات جغرافیایی خروج و شناسه ادمین تغییر‌دهنده (در صورت ثبت توسط مدیر)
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

        // ثبت دستی یا ویرایش رکورد تردد همراه با کنترل تکراری/هم‌پوشان نبودن بازه زمانی، بررسی مجوز و ثبت در اعلانات
        public async Task<(bool Success, string ErrorMessage)> SaveOrUpdateManualAttendanceWithValidationAsync(
            int? editingAttendanceId,
            int employeeId,
            DateTime inTime,
            DateTime outTime,
            int? adminId,
            string auditReason,
            sqlite_web.Components.Models.Calendar.PCalendar calManager)
        {
            if (outTime <= inTime)
            {
                return (false, calManager.Translate("PCal_Archive_EndBeforeStartErr"));
            }

            string validationError = string.Empty;

            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    // واکشی ترددهای ثبت‌شده در همان روز برای جلوگیری از ثبت بازه تکراری یا هم‌پوشان
                    var sameDayLogs = await db.Attendances
                        .Where(a => a.EmployeeId == employeeId
                                 && a.ClockInTime.HasValue
                                 && a.ClockInTime.Value.Date == inTime.Date
                                 && (!editingAttendanceId.HasValue || a.Id != editingAttendanceId.Value))
                        .ToListAsync();

                    foreach (var ex in sameDayLogs)
                    {
                        DateTime exIn = ex.ClockInTime!.Value;
                        DateTime exOut = ex.ClockOutTime ?? DateTime.Now;

                        if (exIn.Hour == inTime.Hour && exIn.Minute == inTime.Minute &&
                            exOut.Hour == outTime.Hour && exOut.Minute == outTime.Minute)
                        {
                            validationError = string.Format(
                                calManager.Translate("PCal_Archive_DuplicateTimeErr"),
                                exIn.ToString("HH:mm"),
                                exOut.ToString("HH:mm"));
                            return false;
                        }

                        if (inTime < exOut && outTime > exIn)
                        {
                            validationError = string.Format(
                                calManager.Translate("PCal_Archive_OverlapTimeErr"),
                                inTime.ToString("HH:mm"),
                                outTime.ToString("HH:mm"),
                                exIn.ToString("HH:mm"),
                                exOut.ToString("HH:mm"));
                            return false;
                        }
                    }

                    var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId);
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{emp?.FullName ?? "-"}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{actorAdmin.Username}»</span>";

                    // حالت اول: ویرایش ساعت ورود و خروج یک تردد موجود همراه با ثبت سابقه تغییر در Audit Log
                    if (editingAttendanceId.HasValue)
                    {
                        var att = await db.Attendances.FirstOrDefaultAsync(a => a.Id == editingAttendanceId.Value);
                        if (att == null) return false;

                        db.AttendanceEditLogs.Add(new AttendanceEditLog
                        {
                            AttendanceId = att.Id,
                            AdminId = actorAdmin.Id,
                            AdminUsername = actorAdmin.Username,
                            EditDate = DateTime.Now,
                            OldClockInTime = att.ClockInTime,
                            OldClockOutTime = att.ClockOutTime,
                            NewClockInTime = inTime,
                            NewClockOutTime = outTime,
                            Reason = auditReason
                        });

                        att.ClockInTime = inTime;
                        att.ClockOutTime = outTime;
                        att.LastModifiedByAdminId = actorAdmin.Id;
                        db.Attendances.Update(att);
                        await db.SaveChangesAsync();

                        await LogNotificationAsync(
                            category: "Timesheet",
                            subCategory: "ManualAttendanceEdit",
                            messageKey: "PCal_AdminPanel_ManualEditSuccess",
                            args: new object[] { $"{coloredEmp} ({inTime:yyyy-MM-dd} | {inTime:HH:mm}-{outTime:HH:mm}) - {coloredAdmin}" },
                            notificationType: "Warning",
                            actorAdmin: actorAdmin,
                            targetEmployee: emp,
                            eventDateTime: inTime
                        );
                    }
                    // حالت دوم: ثبت دستی یک تردد جدید توسط ادمین
                    else
                    {
                        db.Attendances.Add(new Attendance
                        {
                            EmployeeId = employeeId,
                            ClockInTime = inTime,
                            ClockOutTime = outTime,
                            CreationDate = DateTime.Now,
                            EntrySource = "AdminManual",
                            CreatedByAdminId = actorAdmin.Id,
                            LastModifiedByAdminId = actorAdmin.Id
                        });
                        await db.SaveChangesAsync();

                        await LogNotificationAsync(
                            category: "Timesheet",
                            subCategory: "ManualAttendanceAdd",
                            messageKey: "PCal_AdminPanel_ManualAddSuccess",
                            args: new object[] { $"{coloredEmp} ({inTime:yyyy-MM-dd} | {inTime:HH:mm}-{outTime:HH:mm}) - {coloredAdmin}" },
                            notificationType: "Success",
                            actorAdmin: actorAdmin,
                            targetEmployee: emp,
                            eventDateTime: inTime
                        );
                    }

                    return true;
                },
                sourceLocation: "PersonnelService.SaveOrUpdateManualAttendanceWithValidationAsync");

            if (!authorized)
                return (false, calManager.Translate("PCal_AdminPanel_NoPermissionTitle"));

            return (success, validationError);
        }

        // متد سازگار قبلی جهت حفظ سازگاری با سایر بخش‌های برنامه
        public async Task<bool> SaveOrUpdateManualAttendanceAsync(
            int? editingAttendanceId,
            int employeeId,
            DateTime inTime,
            DateTime outTime,
            int? adminId,
            string auditReason)
        {
            var cal = new sqlite_web.Components.Models.Calendar.PCalendar { CurrentLanguage = "fa" };
            var res = await SaveOrUpdateManualAttendanceWithValidationAsync(
                editingAttendanceId, employeeId, inTime, outTime, adminId, auditReason, cal);
            return res.Success;
        }

        // ثبت رویدادهای عملیاتی ماهنامه (چاپ، خروجی اکسل و ثبت سریع) در تاریخچه اعلانات سرور
        public async Task LogTimesheetActivityAsync(
            int employeeId,
            int? adminId,
            string subCategory,
            string messageKey,
            string detailText,
            string notificationType = "Info")
        {
            await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId);
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{emp?.FullName ?? "-"}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{actorAdmin.Username}»</span>";

                    await LogNotificationAsync(
                        category: "Timesheet",
                        subCategory: subCategory,
                        messageKey: messageKey,
                        args: new object[] { detailText, coloredEmp, coloredAdmin },
                        notificationType: notificationType,
                        actorAdmin: actorAdmin,
                        targetEmployee: emp
                    );
                    return true;
                },
                sourceLocation: "PersonnelService.LogTimesheetActivityAsync");
        }


        // حذف تکی یک رکورد تردد از کارنامه پرسنل همراه با راستی‌آزمایی مجوز DeleteEmployee در کلاس پایه
        public async Task<Attendance?> DeleteAttendanceRecordAsync(int attendanceId, int? actorAdminId = null)
        {
            // اجرای عملیات حذف تنها پس از تایید سطح دسترسی حذف ادمین در دیتابیس
            var (authorized, deletedAtt) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.DeleteEmployee,
                async (db, _) =>
                {
                    var att = await db.Attendances.FirstOrDefaultAsync(a => a.Id == attendanceId);
                    if (att == null) return null;

                    db.Attendances.Remove(att);
                    await db.SaveChangesAsync();
                    return att;
                });

            return authorized ? deletedAtt : null;
        }

        // مدل نگهداری نتایج خلاصه کارکرد ماهانه و روزهای کاری پرسنل برای پنجره کارنامه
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
                // جداسازی رکوردها و روزهای غیرتعطیل ماه در تقویم میلادی و ترکی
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
                // در حالت انتخاب همه ماه‌ها، تمام رکوردها لحاظ شده و کل روزهای ماه صفر می‌ماند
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

                if (totalDuration <= 0)
                    continue;

                workedDates.Add(clockIn.Date);

                // احتساب کل زمان کارکرد روزهای تعطیل به عنوان ۱۰۰٪ اضافه کاری
                bool isHoliday = offDaysList.Contains(clockIn.DayOfWeek.ToString()) || specialHolidayDates.Contains(clockIn.ToString("yyyy-MM-dd"));
                if (isHoliday)
                {
                    if (isOvertimeEnabled)
                        totalOvertimeMinutes += totalDuration;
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

            // اعمال تهاتر کسری کار از اضافه کاری در صورت عبور از آستانه مجاز
            if (isOvertimeEnabled && totalDeficitMinutes >= thresholdMinutes)
            {
                double compensation = Math.Min(totalOvertimeMinutes, totalDeficitMinutes);
                totalOvertimeMinutes -= compensation;
                totalRegularMinutes += compensation;
            }
            else if (!isOvertimeEnabled)
            {
                totalOvertimeMinutes = 0;
            }

            double combinedMinutes = totalRegularMinutes + totalOvertimeMinutes;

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

            // ساخت شیء خروجی نهایی ماهنامه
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

            // تبدیل ساعات شروع و پایان موظفی به TimeSpan و محاسبه سقف دقایق موظفی یک روز کامل
            TimeSpan regStart = TimeSpan.TryParse(startTimeStr, out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(endTimeStr, out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            int maxExpectedRegularMinutes = Math.Max(0, (int)(regEnd - regStart).TotalMinutes);

            // جداسازی لیست روزهای تعطیل هفتگی و روزهای تعطیل خاص تقویم
            var offDaysList = offDaysStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(d => d.Trim())
                                        .ToList();

            var specialHolidayDates = (settings?.SpecialHolidays ?? string.Empty)
                                        .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                                        .Select(d => d.Trim())
                                        .ToHashSet();

            // محاسبه تعداد روزهای واقعی ماه انتخاب‌شده بر اساس تقویم فعال (۲۸ تا ۳۱ روز)
            int daysInMonth = calManager.GetDaysInMonthDynamic(targetYear.ToString(), targetMonth.ToString("D2"));

            // تعریف متغیرهای تجمیعی دقایق موظفی، اضافه کاری و کسورات کل ماه
            int sumRegularMinutes = 0;
            int sumOvertimeMinutes = 0;
            int sumTotalDeductionMinutes = 0;

            // پیمایش تک‌تک روزهای ماه از روز اول تا آخرین روز ماه
            for (int day = 1; day <= daysInMonth; day++)
            {
                // تبدیل تاریخ روز جاری تقویم فعال به تاریخ میلادی استاندارد
                DateTime currentDayDate = calManager.ParseFormFieldsToDateTime(
                    targetYear.ToString(),
                    targetMonth.ToString("D2"),
                    day.ToString("D2"),
                    "12:00"
                ).Date;

                // تشخیص تعطیل بودن روز (تعطیل هفتگی یا تعطیل خاص ثبت‌شده)
                bool isHoliday = offDaysList.Contains(currentDayDate.DayOfWeek.ToString())
                                 || specialHolidayDates.Contains(currentDayDate.ToString("yyyy-MM-dd"));

                // افزایش شمارنده روزهای کاری موظفی ماه در صورت غیرتعطیل بودن روز
                if (!isHoliday) result.ExpectedWorkingDaysCount++;

                // استخراج تمام ورود و خروج‌های ثبت‌شده کارمند در همین روز
                var dayLogs = allEmpAttendances
                    .Where(a => a.ClockInTime!.Value.Date == currentDayDate)
                    .OrderBy(a => a.ClockInTime)
                    .ToList();

                // بررسی وجود ثبت دستی یا تایید مرخصی توسط ادمین برای این تاریخ
                var savedOverride = manualOverrides.FirstOrDefault(m => m.WorkDate.Date == currentDayDate && m.IsManuallyOverridden);

                // ساخت مدل ردیف روز جاری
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

                    // محاسبه اضافه کاری واقعی روز در صورت حضور کارمند خارج از بازه موظفی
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

                    // اعمال قانون مرخصی با حقوق (بدون کسر از ساعت کاری + حفظ اضافه کاری)
                    if (savedOverride.DayStatusType == "PaidLeave")
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = actualOvertimeMins;
                        dayItem.Status = DailySheetStatus.PaidLeave;
                        if (dayItem.OvertimeMinutes > 0) result.WorkedDaysCount++;
                    }
                    // اعمال قانون مرخصی استعلاجی پزشکی (بدون کسر از ساعت کاری + حفظ اضافه کاری)
                    else if (savedOverride.DayStatusType == "SickLeave")
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = actualOvertimeMins;
                        dayItem.Status = DailySheetStatus.SickLeave;
                        if (dayItem.OvertimeMinutes > 0) result.WorkedDaysCount++;
                    }
                    // اعمال قانون مرخصی بدون حقوق (کسر معادل یک روز موظفی کامل + حفظ اضافه کاری)
                    else if (savedOverride.DayStatusType == "UnpaidLeave")
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = actualOvertimeMins;
                        dayItem.UnpaidAbsenceDeductedMinutes = maxExpectedRegularMinutes;
                        dayItem.Status = DailySheetStatus.UnpaidLeave;
                        result.AbsentDaysCount++;
                        if (dayItem.OvertimeMinutes > 0) result.WorkedDaysCount++;
                    }
                    // اعمال مقادیر دستی مستقیم ثبت‌شده توسط ادمین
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
                    // اگر در این روز هیچ ورود و خروجی ثبت نشده باشد
                    if (!dayLogs.Any())
                    {
                        dayItem.RegularMinutes = 0;
                        dayItem.OvertimeMinutes = 0;
                        dayItem.Status = isHoliday ? DailySheetStatus.Holiday : DailySheetStatus.Absent;
                        if (!isHoliday) result.AbsentDaysCount++;
                    }
                    // اگر در این روز یک یا چند تردد ثبت شده باشد
                    else
                    {
                        double dayReg = 0;
                        double dayOver = 0;

                        // پیمایش تمام ورود و خروج‌های روز جاری و تفکیک دقایق موظفی و اضافه کاری
                        foreach (var rec in dayLogs)
                        {
                            DateTime cIn = rec.ClockInTime!.Value;
                            DateTime cOut = rec.ClockOutTime ?? DateTime.Now;
                            double duration = (cOut - cIn).TotalMinutes;
                            if (duration <= 0) continue;

                            // در روز تعطیل کل کارکرد به عنوان ۱۰۰٪ اضافه کاری محاسبه می‌شود
                            if (isHoliday)
                            {
                                if (isOvertimeEnabled) dayOver += duration;
                                continue;
                            }

                            DateTime shiftStart = currentDayDate.Add(regStart);
                            DateTime shiftEnd = currentDayDate.Add(regEnd);

                            // محاسبه اضافه کاری قبل از شروع رسمی شیفت
                            if (isOvertimeEnabled && cIn < shiftStart)
                            {
                                DateTime earlyEnd = cOut < shiftStart ? cOut : shiftStart;
                                dayOver += (earlyEnd - cIn).TotalMinutes;
                            }

                            // محاسبه کارکرد عادی در بازه مجاز ساعت موظفی
                            DateTime effIn = cIn < shiftStart ? shiftStart : cIn;
                            DateTime effOut = cOut > shiftEnd ? shiftEnd : cOut;
                            if (effIn < effOut)
                            {
                                dayReg += (effOut - effIn).TotalMinutes;
                            }

                            // محاسبه اضافه کاری بعد از پایان رسمی شیفت
                            if (isOvertimeEnabled && cOut > shiftEnd)
                            {
                                DateTime lateOverStart = cIn > shiftEnd ? cIn : shiftEnd;
                                dayOver += (cOut - lateOverStart).TotalMinutes;
                            }
                        }

                        dayItem.RegularMinutes = (int)Math.Round(dayReg);
                        dayItem.OvertimeMinutes = isOvertimeEnabled ? (int)Math.Round(dayOver) : 0;

                        // اگر کارمند در روز غیرتعطیل هیچ حضوری در تایم موظفی نداشته باشد (فقط اضافه کاری داشته باشد)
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

                                    // اعمال کسر دیرکرد در صورت عبور تاخیر از فرجه مجاز روزانه
                                    if (lateMins > lateGraceMinutes)
                                    {
                                        dayItem.LatePenaltyDeductedMinutes = lateMins;
                                    }
                                }
                            }

                            if (dayItem.RegularMinutes > 0 || dayItem.OvertimeMinutes > 0)
                                result.WorkedDaysCount++;

                            // تعیین وضعیت نهایی ردیف روز (تعطیل، کامل موظفی یا ناقص موظفی)
                            if (isHoliday)
                                dayItem.Status = DailySheetStatus.Holiday;
                            else if (dayItem.RegularMinutes >= maxExpectedRegularMinutes && dayItem.LatePenaltyDeductedMinutes == 0)
                                dayItem.Status = DailySheetStatus.Complete;
                            else
                                dayItem.Status = DailySheetStatus.Incomplete;
                        }
                    }
                }

                // افزودن مقادیر روز جاری به جمع کل ماه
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

            // محاسبه جمع کل نهایی ماه و قالب‌بندی خروجی‌ها به فرمت ساعت و دقیقه
            int combinedMins = sumRegularMinutes + sumOvertimeMinutes;
            result.TotalRegularHours = $"{sumRegularMinutes / 60:00}:{sumRegularMinutes % 60:00}";
            result.TotalOvertimeHours = $"{sumOvertimeMinutes / 60:00}:{sumOvertimeMinutes % 60:00}";
            result.TotalCombinedHours = $"{combinedMins / 60:00}:{combinedMins % 60:00}";
            result.TotalLatePenaltyHours = $"{sumTotalDeductionMinutes / 60:00}:{sumTotalDeductionMinutes % 60:00}";

            return result;
        }
        // ذخیره دستی کارکرد نهایی یا مرخصی یک روز در سرور همراه با راستی‌آزمایی مجوز EditEmployee و ثبت اعلان در تاریخچه
        public async Task<bool> SaveManualDailyOverrideAsync(
            int employeeId,
            DateTime workDate,
            int finalRegularMinutes,
            int finalOvertimeMinutes,
            string dayStatusType,
            string? adminNote,
            int? adminId)
        {
            // اجرای ایمن عملیات در اسکوپ ایزوله دیتابیس با بررسی مجوز ویرایش در کلاس پایه
            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    // جستجوی رکورد خلاصه کارکرد برای تاریخ انتخاب‌شده
                    var targetDate = workDate.Date;
                    var existing = await db.DailyWorkSummaries
                        .FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.WorkDate == targetDate);

                    // ایجاد رکورد جدید در صورت نبود سابقه قبلی برای آن روز
                    if (existing == null)
                    {
                        existing = new DailyWorkSummary
                        {
                            EmployeeId = employeeId,
                            WorkDate = targetDate
                        };
                        db.DailyWorkSummaries.Add(existing);
                    }

                    // ثبت مقادیر نهایی، نوع وضعیت روز، یادداشت ادمین و شناسه مدیر ثبت‌کننده
                    existing.FinalRegularMinutes = Math.Max(0, finalRegularMinutes);
                    existing.FinalOvertimeMinutes = Math.Max(0, finalOvertimeMinutes);
                    existing.DayStatusType = string.IsNullOrWhiteSpace(dayStatusType) ? "Normal" : dayStatusType;
                    existing.IsManuallyOverridden = true;
                    existing.AdminNote = adminNote;
                    existing.ModifiedByAdminId = actorAdmin.Id;
                    existing.UpdatedAt = DateTime.Now;

                    // ذخیره نهایی تغییرات در جدول خلاصه کارکرد روزانه دیتابیس
                    await db.SaveChangesAsync();

                    // واکشی مشخصات کارمند هدف جهت ثبت دقیق در تاریخچه اعلانات سرور
                    var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId);
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{emp?.FullName ?? "-"}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{actorAdmin.Username}»</span>";
                    string dateText = targetDate.ToString("yyyy-MM-dd");

                    // ثبت اعلان متناسب با نوع عملیات (اصلاح دستی ساعات یا ثبت مرخصی با حقوق/استعلاجی/بدون حقوق)
                    if (existing.DayStatusType == "Normal")
                    {
                        await LogNotificationAsync(
                            category: "Timesheet",
                            subCategory: "ManualDailySave",
                            messageKey: "PCal_Notif_MonthlyManualSaved",
                            args: new object[] { dateText, coloredEmp, coloredAdmin },
                            notificationType: "Info",
                            actorAdmin: actorAdmin,
                            targetEmployee: emp,
                            eventDateTime: targetDate
                        );
                    }
                    else
                    {
                        await LogNotificationAsync(
                            category: "Timesheet",
                            subCategory: "LeaveRecorded",
                            messageKey: "PCal_Notif_MonthlyLeaveSaved",
                            args: new object[] { existing.DayStatusType, dateText, coloredEmp, coloredAdmin },
                            notificationType: "Warning",
                            actorAdmin: actorAdmin,
                            targetEmployee: emp,
                            eventDateTime: targetDate
                        );
                    }

                    return true;
                },
                sourceLocation: "PersonnelService.SaveManualDailyOverrideAsync");

            // بازگرداندن نتیجه نهایی تنها در صورت تایید مجوز و موفقیت ذخیره و ثبت اعلان
            return authorized && success;
        }


        // بازنشانی یک روز به محاسبه خودکار سیستم همراه با راستی‌آزمایی مجوز EditEmployee و ثبت اعلان در تاریخچه
        public async Task<bool> ResetManualDailyOverrideAsync(int employeeId, DateTime workDate, int? adminId)
        {
            // اجرای ایمن عملیات حذف اصلاح دستی در اسکوپ ایزوله دیتابیس با بررسی مجوز ویرایش
            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    // جستجوی رکورد خلاصه کارکرد دستی ثبت‌شده برای تاریخ انتخاب‌شده
                    var targetDate = workDate.Date;
                    var existing = await db.DailyWorkSummaries
                        .FirstOrDefaultAsync(d => d.EmployeeId == employeeId && d.WorkDate == targetDate);

                    // حذف رکورد دستی در صورت وجود و بازگرداندن محاسبات آن روز به حالت خودکار سیستم
                    if (existing != null)
                    {
                        db.DailyWorkSummaries.Remove(existing);
                        await db.SaveChangesAsync();

                        // واکشی مشخصات کارمند هدف جهت ثبت دقیق در تاریخچه اعلانات سرور
                        var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == employeeId);
                        string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{emp?.FullName ?? "-"}»</span>";
                        string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{actorAdmin.Username}»</span>";

                        // ثبت رویداد بازنشانی در جدول تاریخچه اعلانات مدیریتی
                        await LogNotificationAsync(
                            category: "Timesheet",
                            subCategory: "ManualDailyReset",
                            messageKey: "PCal_Notif_MonthlyReset",
                            args: new object[] { targetDate.ToString("yyyy-MM-dd"), coloredEmp, coloredAdmin },
                            notificationType: "Info",
                            actorAdmin: actorAdmin,
                            targetEmployee: emp,
                            eventDateTime: targetDate
                        );
                    }

                    return true;
                },
                sourceLocation: "PersonnelService.ResetManualDailyOverrideAsync");

            // بازگرداندن نتیجه نهایی تنها در صورت تایید سطح دسترسی و موفقیت عملیات
            return authorized && success;
        }

        // واکشی تاریخ اولین تردد ثبت‌شده کارمند جهت کنترل اعتبار تاریخ شروع به کار
        public async Task<DateTime?> GetEarliestAttendanceDateAsync(int employeeId)
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت خواندن قدیمی‌ترین تاریخ حضور کارمند
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.Attendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue)
                .OrderBy(a => a.ClockInTime)
                .Select(a => (DateTime?)a.ClockInTime!.Value.Date)
                .FirstOrDefaultAsync();
        }

        // واکشی تاریخ آخرین تردد ثبت‌شده کارمند جهت باز کردن پیش‌فرض ماهنامه روی آن ماه
        public async Task<DateTime?> GetLatestAttendanceDateAsync(int employeeId)
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت خواندن جدیدترین تاریخ حضور کارمند
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.Attendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue)
                .OrderByDescending(a => a.ClockInTime)
                .Select(a => (DateTime?)a.ClockInTime!.Value.Date)
                .FirstOrDefaultAsync();
        }

        // ادغام انتخابی ترددهای تیک‌خورده توسط ادمین به یک تردد واحد همراه با بررسی سطح دسترسی، Audit Log و ثبت اعلان
        public async Task<bool> MergeSelectedAttendancesAsync(
            List<int> selectedLogIds,
            DateTime finalInTime,
            DateTime finalOutTime,
            int? adminId)
        {
            // اعتبارسنجی اولیه ورودی‌ها: انتخاب حداقل ۲ تردد و منطقی بودن بازه ساعت ورود و خروج
            if (selectedLogIds == null || selectedLogIds.Count < 2 || finalOutTime < finalInTime)
                return false;

            // اجرای ایمن عملیات در اسکوپ ایزوله دیتابیس با راستی‌آزمایی مجوز ویرایش در کلاس پایه
            var (authorized, success) = await ExecuteAuthorizedAsync(
                adminId,
                AdminPermissionType.EditEmployee,
                async (db, actorAdmin) =>
                {
                    // واکشی رکوردهای تردد تیک‌خورده توسط ادمین به ترتیب زمانی ساعت ورود
                    var targetLogs = await db.Attendances
                        .Where(a => selectedLogIds.Contains(a.Id))
                        .OrderBy(a => a.ClockInTime)
                        .ToListAsync();

                    // اطمینان از وجود حداقل ۲ رکورد معتبر در دیتابیس برای ادغام
                    if (targetLogs.Count < 2) return false;

                    // انتخاب اولین رکورد به عنوان رکورد مرجع جهت حفظ تاریخچه تغییرات
                    var primaryLog = targetLogs.First();

                    // ثبت رویداد ادغام در جدول تاریخچه ویرایش‌های تردد (Audit Log) با هویت واقعی ادمین آنلاین
                    db.AttendanceEditLogs.Add(new AttendanceEditLog
                    {
                        AttendanceId = primaryLog.Id,
                        AdminId = actorAdmin.Id,
                        AdminUsername = actorAdmin.Username,
                        EditDate = DateTime.Now,
                        OldClockInTime = primaryLog.ClockInTime,
                        OldClockOutTime = primaryLog.ClockOutTime,
                        NewClockInTime = finalInTime,
                        NewClockOutTime = finalOutTime,
                        Reason = $"Merged {targetLogs.Count} attendance records"
                    });

                    // به‌روزرسانی رکورد مرجع با ساعت‌های نهایی و حذف رکوردهای تکراری تیک‌خورده
                    primaryLog.ClockInTime = finalInTime;
                    primaryLog.ClockOutTime = finalOutTime;
                    primaryLog.LastModifiedByAdminId = actorAdmin.Id;
                    db.Attendances.Update(primaryLog);

                    db.Attendances.RemoveRange(targetLogs.Skip(1));
                    await db.SaveChangesAsync();

                    // واکشی مشخصات کارمند مربوطه جهت ثبت اعلان چندزبانه در تاریخچه اعلانات سرور
                    var emp = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Id == primaryLog.EmployeeId);
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{emp?.FullName ?? "-"}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{actorAdmin.Username}»</span>";

                    // ثبت رویداد ادغام ترددها در تاریخچه اعلانات مدیریتی
                    await LogNotificationAsync(
                        category: "Attendance",
                        subCategory: "AttendanceMerged",
                        messageKey: "PCal_Notif_AttendanceMerged",
                        args: new object[] { targetLogs.Count, coloredEmp, finalInTime.ToString("yyyy-MM-dd"), coloredAdmin },
                        notificationType: "Warning",
                        actorAdmin: actorAdmin,
                        targetEmployee: emp,
                        eventDateTime: finalInTime
                    );

                    return true;
                },
                sourceLocation: "PersonnelService.MergeSelectedAttendancesAsync");

            // بازگرداندن نتیجه نهایی تنها در صورت تایید مجوز امنیتی و موفقیت کامل عملیات
            return authorized && success;
        }
        // مدل جامع نگهداری وضعیت مالی و سند قطعی ماهانه یک کارمند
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
        /// مجموعه متدهای واکشی سند قطعی ماهانه، وضعیت بدهی/مساعده و ثبت یا ویرایش تک‌سند ماهانه و مالی
               // واکشی سند قطعی ماهانه و محاسبه دقیق وضعیت بدهی، مساعده و حقوق کارمند تا پایان ماه انتخاب‌شده
        // واکشی سند قطعی ماهانه و محاسبه کل بدهی جاری کارمند در سیستم همراه با ارقام مالی ماه انتخاب‌شده
        public async Task<EmployeeMonthFinancialOverview> GetEmployeeMonthFinancialOverviewAsync(
            int employeeId,
            int targetYear,
            int targetMonth,
            string calendarType)
        {
            // ایجاد اسکوپ ایزوله دیتابیس جهت جلوگیری از تداخل هم‌زمانی DbContext در Blazor
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // ساخت شیء خروجی برای نگهداری گزارش مالی و سند قطعی ماه
            var overview = new EmployeeMonthFinancialOverview();

            // جستجوی سند قطعی ثبت‌شده برای این کارمند در سال، ماه و تقویم انتخاب‌شده
            overview.ExistingArchive = await db.MonthlyTimesheetArchives
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.EmployeeId == employeeId
                                       && a.TargetYear == targetYear
                                       && a.TargetMonth == targetMonth
                                       && a.CalendarType == calendarType);

            // واکشی تمام تراکنش‌های مالی ثبت‌شده کارمند در کل سیستم (تا بدهی کل هرگز در ماه‌های دیگر صفر نشان داده نشود)
            var allTransactions = await db.EmployeeFinancialTransactions
                .AsNoTracking()
                .Where(t => t.EmployeeId == employeeId)
                .OrderByDescending(t => t.TransactionDate)
                .ThenByDescending(t => t.Id)
                .ToListAsync();

            // فیلتر کردن تراکنش‌های مالی مربوط به همین سال و ماه انتخاب‌شده جهت نمایش در فرم ویرایش ماه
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

            // محاسبه کل بدهی قطعی و جاری کارمند به شرکت (هرگز در ماه‌های دیگر صفر نمی‌شود)
            overview.CurrentTotalCompanyDebt = Math.Max(0m, totalAllAdvances - totalAllRepaid);

            // بازگرداندن گزارش کامل مالی و سند ماه
            return overview;
        }

        // ثبت نهایی یا ویرایش سند قطعی کارکرد ماهانه و تسویه مالی بدون ایجاد سند تکراری در دیتابیس
        public async Task<bool> SaveOrUpdateMonthlyArchiveAndPayrollAsync(
            int employeeId,
            int targetYear,
            int targetMonth,
            string calendarType,
            EmployeeMonthlySheetResult currentSheet,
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
                    // تبدیل مقادیر ساعات متنی ماهنامه به مجموع دقایق جهت نگهداری دقیق در سند
                    int regMins = currentSheet.Days.Sum(d => d.RegularMinutes);
                    int overMins = currentSheet.Days.Sum(d => d.OvertimeMinutes);
                    int dedMins = currentSheet.Days.Sum(d => d.LatePenaltyDeductedMinutes + d.UnpaidAbsenceDeductedMinutes);

                    // سریال‌سازی وضعیت روزهای ماه (تعطیلات، مرخصی‌ها و ساعات روزانه) برای مصون ماندن از تغییرات آینده قوانین
                    string snapshotJson = System.Text.Json.JsonSerializer.Serialize(currentSheet.Days.Select(d => new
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

                    // بررسی وجود سند قبلی برای همین کارمند در همین سال، ماه و تقویم جهت جلوگیری از ثبت چند سند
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

                    // ذخیره نهایی تغییرات سند کارکرد ماهانه در دیتابیس
                    await db.SaveChangesAsync();

                    // پاکسازی تراکنش‌های مالی قبلی متصل به همین سند در صورت ویرایش مجدد سند این ماه
                    var oldLinkedTransactions = await db.EmployeeFinancialTransactions
                        .Where(t => t.TimesheetArchiveId == archive.Id)
                        .ToListAsync();

                    if (oldLinkedTransactions.Any())
                    {
                        db.EmployeeFinancialTransactions.RemoveRange(oldLinkedTransactions);
                        await db.SaveChangesAsync();
                    }

                    // واکشی تراکنش‌های مالی کارمند فقط تا پیش از ماه انتخاب‌شده (جلوگیری از نشت بدهی ماه‌های آینده)
                    var priorTransactions = await db.EmployeeFinancialTransactions
                        .Where(t => t.EmployeeId == employeeId
                                 && (t.TargetYear < targetYear || (t.TargetYear == targetYear && t.TargetMonth < targetMonth)))
                        .ToListAsync();

                    // محاسبه مجموع مساعده‌های دریافتی کارمند تا پیش از این ماه
                    decimal priorAdvances = priorTransactions
                        .Where(t => t.TransactionType == FinancialTransactionType.AdvanceTaken || t.TransactionType == FinancialTransactionType.CompanyLoan)
                        .Sum(t => t.Amount);

                    // محاسبه مجموع تسویه‌ها و کسورات بدهی کارمند تا پیش از این ماه
                    decimal priorRepayments = priorTransactions
                        .Where(t => t.TransactionType == FinancialTransactionType.DebtRepayment)
                        .Sum(t => t.Amount);

                    // محاسبه مانده بدهی واقعی کارمند پیش از شروع تراکنش‌های این ماه
                    decimal previousDebt = Math.Max(0m, priorAdvances - priorRepayments);
                    decimal runningDebt = previousDebt;

                    // ۱. ثبت مساعده جدید دریافتی در همین ماه (در صورت بزرگتر از صفر بودن)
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

                    // ۳. ثبت خالص حقوق پرداخت‌شده به کارمند در این ماه (پس از کسر بدهی/مساعده)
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

                    // ذخیره یکجای تراکنش‌های مالی جدید در بانک اطلاعاتی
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
                sourceLocation: "PersonnelService.SaveOrUpdateMonthlyArchiveAndPayrollAsync");

            // بازگرداندن نتیجه نهایی تنها در صورت تایید مجوز امنیتی و موفقیت کامل عملیات
            return authorized && success;
        }
        /// مجموعه متدهای واکشی سند قطعی ماهانه، وضعیت بدهی/مساعده و ثبت یا ویرایش تک‌سند ماهانه و مالی
        /// </summary>
        /// 
                // استخراج نوع تقویم رسمی اختصاصی بر اساس دسته اصلی (شعبه) کارمند
        public string GetEmployeeOfficialCalendarType(Employee? emp, IEnumerable<PersonnelCategory>? allCategories = null)
        {
            if (emp?.MainCategory != null && !string.IsNullOrWhiteSpace(emp.MainCategory.CalendarType))
                return emp.MainCategory.CalendarType;

            if (emp?.MainCategoryId.HasValue == true && allCategories != null)
            {
                var mainCat = allCategories.FirstOrDefault(c => c.Id == emp.MainCategoryId.Value);
                if (mainCat != null && !string.IsNullOrWhiteSpace(mainCat.CalendarType))
                    return mainCat.CalendarType;
            }

            return "Persian";
        }
        // تولید محتوای استاندارد اکسل با حفظ فرمت متنی کد ملی، چیدمان راست‌به‌چپ/چپ‌به‌راست و رنگ‌بندی ردیف‌ها
        public string BuildFormattedExcelHtml(
            string title,
            string empName,
            string empCode,
            string branchPath,
            string periodText,
            string totalReg,
            string totalOver,
            string totalPenalty,
            string totalCombined,
            string workedDaysText,
            bool isRtl,
            sqlite_web.Components.Models.Calendar.PCalendar cal,
            IEnumerable<(string Date, string Day, string StatusText, string BgColor, int LogsCount, string Penalty, string Regular, string Overtime, string Total, string Note)> rows)
        {
            string dir = isRtl ? "rtl" : "ltr";
            string align = isRtl ? "right" : "left";
            var sb = new System.Text.StringBuilder();

            // تعریف هدرهای استاندارد اکسل و استایل‌های جدول، سلول‌های متنی کد ملی و رنگ‌بندی
            sb.AppendLine("<html xmlns:o='urn:schemas-microsoft-com:office:office' xmlns:x='urn:schemas-microsoft-com:office:excel' xmlns='http://w3.org'>");
            sb.AppendLine("<head><meta charset='utf-8' />");
            sb.AppendLine("<style>");
            sb.AppendLine("table { border-collapse: collapse; font-family: Tahoma, Arial, sans-serif; font-size: 11pt; width: 100%; }");
            sb.AppendLine("th, td { border: 1px solid #999999; padding: 6px 10px; text-align: center; vertical-align: middle; }");
            sb.AppendLine("th { background-color: #212529; color: #ffffff; font-weight: bold; }");
            sb.AppendLine(".text-cell { mso-number-format:'\\@'; }");
            sb.AppendLine(".summary-box { background-color: #f1f3f5; font-weight: bold; }");
            sb.AppendLine("</style></head>");
            sb.AppendLine($"<body dir='{dir}'>");

            // ساخت ردیف‌های عنوان، مشخصات پرسنل، کد ملی و دوره زمانی گزارش
            sb.AppendLine("<table>");
            sb.AppendLine($"<tr><th colspan='9' style='font-size:13pt; background-color:#0d6efd;'>{System.Net.WebUtility.HtmlEncode(title)}</th></tr>");
            sb.AppendLine($"<tr class='summary-box'><td colspan='3' style='text-align:{align};'><strong>{cal.Translate("ThName")}:</strong> {System.Net.WebUtility.HtmlEncode(empName)}</td><td colspan='3' class='text-cell'><strong>{cal.Translate("ThCode")}:</strong> {System.Net.WebUtility.HtmlEncode(empCode)}</td><td colspan='3'><strong>{cal.Translate("PCal_Monthly_SelectEmployee")}</strong> {System.Net.WebUtility.HtmlEncode(periodText)}</td></tr>");
            sb.AppendLine($"<tr class='summary-box'><td colspan='9' style='text-align:{align};'><strong>{cal.Translate("PCal_Profile_ActivityPlaceLabel")}</strong> {System.Net.WebUtility.HtmlEncode(branchPath)}</td></tr>");

            // ساخت سرستون‌های اصلی جدول کارکرد به زبان فعال سیستم
            sb.AppendLine("<tr>");
            sb.AppendLine($"<th>{cal.Translate("PCal_AdminPanel_ThDate")}</th>");
            sb.AppendLine($"<th>{cal.Translate("ThStatus")}</th>");
            sb.AppendLine($"<th>{cal.Translate("PCal_Monthly_LogsCountLabel")}</th>");
            sb.AppendLine($"<th>{cal.Translate("PCal_Monthly_LatePenaltyLabel")}</th>");
            sb.AppendLine($"<th>{cal.Translate("PCal_AdminPanel_RegularLabel")}</th>");
            sb.AppendLine($"<th>{cal.Translate("PCal_AdminPanel_OvertimeLabel")}</th>");
            sb.AppendLine($"<th>{cal.Translate("PCal_AdminPanel_TotalCombinedLabel")}</th>");
            sb.AppendLine($"<th colspan='2'>Note</th>");
            sb.AppendLine("</tr>");

            // درج ردیف‌های روزانه ماه همراه با رنگ پس‌زمینه وضعیت هر روز
            foreach (var r in rows)
            {
                sb.AppendLine($"<tr style='background-color:{r.BgColor};'>");
                sb.AppendLine($"<td class='text-cell' style='text-align:{align}; font-weight:bold;'>{System.Net.WebUtility.HtmlEncode(r.Day)} - {System.Net.WebUtility.HtmlEncode(r.Date)}</td>");
                sb.AppendLine($"<td>{System.Net.WebUtility.HtmlEncode(r.StatusText)}</td>");
                sb.AppendLine($"<td>{r.LogsCount}</td>");
                sb.AppendLine($"<td class='text-cell' style='color:#dc3545; font-weight:bold;'>{System.Net.WebUtility.HtmlEncode(r.Penalty)}</td>");
                sb.AppendLine($"<td class='text-cell' style='color:#0d6efd; font-weight:bold;'>{System.Net.WebUtility.HtmlEncode(r.Regular)}</td>");
                sb.AppendLine($"<td class='text-cell' style='color:#856404; font-weight:bold;'>{System.Net.WebUtility.HtmlEncode(r.Overtime)}</td>");
                sb.AppendLine($"<td class='text-cell' style='color:#198754; font-weight:bold;'>{System.Net.WebUtility.HtmlEncode(r.Total)}</td>");
                sb.AppendLine($"<td colspan='2' style='text-align:{align};'>{System.Net.WebUtility.HtmlEncode(r.Note)}</td>");
                sb.AppendLine("</tr>");
            }

            // درج ردیف جمع کل نهایی کارکرد، کسورات و اضافه‌کاری در انتهای جدول
            sb.AppendLine("<tr style='background-color:#212529; color:#ffc107; font-weight:bold;'>");
            sb.AppendLine($"<td colspan='3'>{cal.Translate("PCal_AdminPanel_FullDaysLabel")}: {System.Net.WebUtility.HtmlEncode(workedDaysText)}</td>");
            sb.AppendLine($"<td class='text-cell'>{System.Net.WebUtility.HtmlEncode(totalPenalty)}</td>");
            sb.AppendLine($"<td class='text-cell'>{System.Net.WebUtility.HtmlEncode(totalReg)}</td>");
            sb.AppendLine($"<td class='text-cell'>{System.Net.WebUtility.HtmlEncode(totalOver)}</td>");
            sb.AppendLine($"<td class='text-cell'>{System.Net.WebUtility.HtmlEncode(totalCombined)}</td>");
            sb.AppendLine("<td colspan='2'></td>");
            sb.AppendLine("</tr>");

            sb.AppendLine("</table></body></html>");
            return sb.ToString();
        }

    }
}