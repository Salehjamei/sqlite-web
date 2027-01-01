using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using sqlite_web.Components.Models;

namespace sqlite_web.Services
{
    // مدل نگهداری نتیجه دریافت مختصات جغرافیایی از مرورگر دستگاه
    public class DeviceLocationResult
    {
        public bool Success { get; set; }
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public double Accuracy { get; set; }
        public string ErrorCode { get; set; } = string.Empty;

        // تولید رشته استاندارد مختصات با فرمت انگلیسی جهت ذخیره در دیتابیس
        public string FormattedCoordinates => Success
            ? $"{Latitude.ToString("F6", CultureInfo.InvariantCulture)}, {Longitude.ToString("F6", CultureInfo.InvariantCulture)}"
            : string.Empty;
    }

    // مدل نگهداری نتیجه اعتبارسنجی موقعیت مکانی پرسنل نسبت به محدوده‌های مجاز
    public class LocationValidationResult
    {
        public bool IsAllowed { get; set; }
        public string MatchedLocationName { get; set; } = string.Empty;
        public string Coordinates { get; set; } = string.Empty;
        public double ClosestDistanceMeters { get; set; }
        public string ErrorKey { get; set; } = string.Empty;
    }

    // سرویس مرکزی دریافت GPS، محاسبه فاصله جغرافیایی، مدیریت مکان‌ها و اعتبارسنجی محدوده مجاز پرسنل (متصل به کلاس پایه امنیتی)
    public class GeoLocationService : BaseSecureService
    {
        // تزریق سرویس ارتباط با جاوااسکریپت مرورگر جهت خواندن مختصات GPS دستگاه
        private readonly IJSRuntime _jsRuntime;

        // سازنده سرویس و ارسال وابستگی‌های زیرساختی به کلاس پایه امنیتی BaseSecureService
        public GeoLocationService(
            IServiceScopeFactory scopeFactory,
            NotificationLogService notificationLogService,
            SystemErrorLoggerService errorLogger,
            IJSRuntime jsRuntime)
            : base(scopeFactory, notificationLogService, errorLogger)
        {
            _jsRuntime = jsRuntime;
        }

        // دریافت مختصات جغرافیایی لحظه‌ای از مرورگر دستگاه
        public async Task<DeviceLocationResult> GetCurrentDeviceLocationAsync()
        {
            try
            {
                // فراخوانی تابع جاوااسکریپت مرورگر جهت دریافت طول و عرض جغرافیایی دستگاه
                var result = await _jsRuntime.InvokeAsync<DeviceLocationResult>("getDeviceLocation");
                return result ?? new DeviceLocationResult { Success = false, ErrorCode = "UNKNOWN" };
            }
            catch
            {
                // بازگرداندن وضعیت ناموفق در صورت بروز خطا در دسترسی مرورگر
                return new DeviceLocationResult { Success = false, ErrorCode = "JS_ERROR" };
            }
        }

        // محاسبه فاصله دقیق بین دو نقطه جغرافیایی بر حسب متر (فرمول استاندارد Haversine)
        public double CalculateDistanceMeters(double lat1, double lon1, double lat2, double lon2)
        {
            // شعاع متوسط کره زمین بر حسب متر
            const double R = 6371000;
            double dLat = (lat2 - lat1) * Math.PI / 180.0;
            double dLon = (lon2 - lon1) * Math.PI / 180.0;

            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                       Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                       Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return R * c;
        }

        // بررسی مجاز بودن تردد کارمند در موقعیت فعلی با پشتیبانی از تردد عادی و مأموریت بین‌شعبه‌ای در کیوسک
        public async Task<LocationValidationResult> ValidateEmployeeLocationAsync(Employee? employee, int? kioskOperatorBranchId = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var activeLocations = await db.AllowedLocations
                .AsNoTracking()
                .Where(l => l.IsActive)
                .ToListAsync();

            var deviceLoc = await GetCurrentDeviceLocationAsync();

            // در صورت نبود هیچ مکان مجازی در سیستم، تردد آزاد است و فقط مختصات ثبت می‌شود
            if (!activeLocations.Any())
            {
                return new LocationValidationResult
                {
                    IsAllowed = true,
                    MatchedLocationName = "FreeMode",
                    Coordinates = deviceLoc.FormattedCoordinates
                };
            }

            // در صورت وجود مکان مجاز فعال، دریافت موقعیت دستگاه اجباری است
            if (!deviceLoc.Success)
            {
                return new LocationValidationResult
                {
                    IsAllowed = false,
                    ErrorKey = deviceLoc.ErrorCode == "PERMISSION_DENIED"
                        ? "PCal_Loc_PermissionDenied"
                        : "PCal_Loc_Unavailable"
                };
            }

            // ۱. استخراج مکان‌های مجاز متناسب با دسته‌بندی سه‌سطحی خود کارمند
            var eligibleLocations = activeLocations.Where(loc =>
                (loc.AllowedMainCategoryId == null || loc.AllowedMainCategoryId == employee?.MainCategoryId) &&
                (loc.AllowedSubCategory1Id == null || loc.AllowedSubCategory1Id == employee?.SubCategory1Id) &&
                (loc.AllowedSubCategory2Id == null || loc.AllowedSubCategory2Id == employee?.SubCategory2Id)
            ).ToList();

            // ۲. پشتیبانی از سفر کاری و مأموریت: افزودن مکان‌های شعبه میزبان در صورت فعال بودن کیوسک توسط مدیر شعبه مقصد
            var hostBranchLocations = new List<AllowedLocation>();
            if (kioskOperatorBranchId.HasValue && kioskOperatorBranchId.Value != employee?.MainCategoryId)
            {
                hostBranchLocations = activeLocations
                    .Where(loc => loc.AllowedMainCategoryId == kioskOperatorBranchId.Value)
                    .ToList();
            }

            if (!eligibleLocations.Any() && !hostBranchLocations.Any())
            {
                return new LocationValidationResult
                {
                    IsAllowed = false,
                    Coordinates = deviceLoc.FormattedCoordinates,
                    ErrorKey = "PCal_Loc_NoCategoryAccess"
                };
            }

            double minDistance = double.MaxValue;

            // بررسی قرارگیری درون شعاع مکان‌های مجاز خود کارمند
            foreach (var loc in eligibleLocations)
            {
                double distance = CalculateDistanceMeters(deviceLoc.Latitude, deviceLoc.Longitude, loc.Latitude, loc.Longitude);
                if (distance < minDistance) minDistance = distance;

                if (distance <= loc.RadiusMeters)
                {
                    return new LocationValidationResult
                    {
                        IsAllowed = true,
                        MatchedLocationName = loc.Name,
                        Coordinates = deviceLoc.FormattedCoordinates,
                        ClosestDistanceMeters = Math.Round(distance)
                    };
                }
            }

            // بررسی قرارگیری درون شعاع مکان‌های شعبه میزبان در حالت تردد بین‌شعبه‌ای
            foreach (var hostLoc in hostBranchLocations)
            {
                double distance = CalculateDistanceMeters(deviceLoc.Latitude, deviceLoc.Longitude, hostLoc.Latitude, hostLoc.Longitude);
                if (distance < minDistance) minDistance = distance;

                if (distance <= hostLoc.RadiusMeters)
                {
                    return new LocationValidationResult
                    {
                        IsAllowed = true,
                        MatchedLocationName = $"{hostLoc.Name} (Guest)",
                        Coordinates = deviceLoc.FormattedCoordinates,
                        ClosestDistanceMeters = Math.Round(distance)
                    };
                }
            }

            return new LocationValidationResult
            {
                IsAllowed = false,
                Coordinates = deviceLoc.FormattedCoordinates,
                ClosestDistanceMeters = Math.Round(minDistance),
                ErrorKey = "PCal_Loc_OutOfRange"
            };
        }

        // ثبت بی‌صدای رویداد موقعیت مکانی در جدول تاریخچه اعلانات سرور بدون نمایش بنر در رابط کاربری
        public async Task LogLocationAuditSilentlyAsync(
            string subCategory,
            string messageKey,
            object[] args,
            int? actorAdminId = null,
            string actorAdminUsername = "Kiosk",
            Employee? targetEmp = null,
            string? eventDate = null,
            string? eventTime = null)
        {
            try
            {
                // ایجاد اسکوپ مستقل دیتابیس جهت ذخیره لاگ مکانی
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // ترجمه پیام اعلان و حذف تگ‌های HTML جهت ذخیره متن خالص
                var pCal = new sqlite_web.Components.Models.Calendar.PCalendar { CurrentLanguage = "fa" };
                var template = pCal.Translate(messageKey);
                var formattedMsg = (args != null && args.Length > 0) ? string.Format(template, args) : template;
                var cleanMsg = System.Text.RegularExpressions.Regex.Replace(formattedMsg, "<.*?>", string.Empty);
                var now = DateTime.Now;

                // افزودن رکورد جدید به جدول تاریخچه اعلانات مدیریتی
                db.AdminNotificationLogs.Add(new AdminNotificationLog
                {
                    Category = "Location",
                    SubCategory = subCategory,
                    MessageKey = messageKey,
                    MessageArgs = (args != null && args.Length > 0) ? System.Text.Json.JsonSerializer.Serialize(args) : null,
                    Message = cleanMsg,
                    NotificationType = "Info",
                    CreatedAt = now,
                    CreatedDate = now.ToString("yyyy-MM-dd"),
                    CreatedTime = now.ToString("HH:mm:ss"),
                    EventDate = eventDate,
                    EventTime = eventTime,
                    AdminId = actorAdminId,
                    AdminUsername = string.IsNullOrWhiteSpace(actorAdminUsername) ? "Kiosk" : actorAdminUsername,
                    EmployeeId = targetEmp?.Id,
                    EmployeeFullName = targetEmp?.FullName ?? "-",
                    EmployeePersonnelCode = targetEmp?.PersonnelCode ?? "-",
                    EmployeePhone = targetEmp?.Phone ?? "-"
                });

                await db.SaveChangesAsync();
            }
            catch { }
        }

        // واکشی اطلاعات مرکز و شعاع مجاز یک مکان از دیتابیس بر اساس نام ثبت‌شده در رکورد تردد
        public async Task<AllowedLocation?> GetAllowedLocationByNameAsync(string? locationName)
        {
            if (string.IsNullOrWhiteSpace(locationName)) return null;

            // ایجاد اسکوپ مستقل دیتابیس جهت خواندن مشخصات مکان
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.AllowedLocations
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.Name == locationName);
        }

        // واکشی لیست کامل مکان‌های جغرافیایی مجاز همراه با اطلاعات دسته‌بندی‌های متصل به صورت ایزوله
        public async Task<List<AllowedLocation>> GetAllAllowedLocationsAsync()
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت بارگذاری مکان‌ها و دسته‌بندی‌های مرتبط
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await db.AllowedLocations
                .Include(l => l.AllowedMainCategory)
                .Include(l => l.AllowedSubCategory1)
                .Include(l => l.AllowedSubCategory2)
                .AsNoTracking()
                .OrderByDescending(l => l.Id)
                .ToListAsync();
        }
        // افزودن دسته‌بندی جدید همراه با تقویم اختصاصی در سطح اول و کنترل دسترسی شعبه مدیر
        public async Task<bool> AddPersonnelCategoryAsync(
            string title,
            int level,
            int? parentId,
            int? actorAdminId = null,
            string calendarType = "Persian")
        {
            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.ManageLocations,
                async (db, actorAdmin) =>
                {
                    // مدیر محدود به یک شعبه اجازه ساخت دسته اصلی جدید در سطح ریشه ندارد
                    if (level == 1 && actorAdmin.AssignedMainCategoryId.HasValue)
                        return false;

                    db.PersonelCategorys.Add(new PersonnelCategory
                    {
                        Title = title,
                        Level = level,
                        ParentId = parentId,
                        CalendarType = level == 1 ? calendarType : "Persian"
                    });

                    await db.SaveChangesAsync();
                    return true;
                },
                sourceLocation: "GeoLocationService.AddPersonnelCategoryAsync");

            return authorized && success;
        }
        // تغییر تقویم رسمی محاسبات و اسناد یک دسته اصلی (شعبه) در دیتابیس
        public async Task<bool> UpdateMainCategoryCalendarTypeAsync(int mainCategoryId, string calendarType, int? actorAdminId)
        {
            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.ManageLocations,
                async (db, actorAdmin) =>
                {
                    if (!CanAdminAccessBranch(actorAdmin, mainCategoryId))
                        return false;

                    var cat = await db.PersonelCategorys.FirstOrDefaultAsync(c => c.Id == mainCategoryId && c.Level == 1);
                    if (cat == null) return false;

                    cat.CalendarType = calendarType;
                    db.PersonelCategorys.Update(cat);
                    await db.SaveChangesAsync();
                    return true;
                },
                sourceLocation: "GeoLocationService.UpdateMainCategoryCalendarTypeAsync");

            return authorized && success;
        }
        // ویرایش عنوان یک دسته‌بندی پرسنلی در دیتابیس همراه با بررسی مجوز و ثبت در اعلانات
        public async Task<bool> UpdatePersonnelCategoryTitleAsync(int categoryId, string newTitle, int? actorAdminId)
        {
            if (string.IsNullOrWhiteSpace(newTitle)) return false;

            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.ManageLocations,
                async (db, actorAdmin) =>
                {
                    var cat = await db.PersonelCategorys.FirstOrDefaultAsync(c => c.Id == categoryId);
                    if (cat == null) return false;

                    string cleanTitle = newTitle.Trim();
                    cat.Title = cleanTitle;
                    db.PersonelCategorys.Update(cat);
                    await db.SaveChangesAsync();

                    string coloredTitle = $"<span style='color: #0d6efd; font-weight: 900;'>«{cleanTitle}»</span>";
                    await LogNotificationAsync(
                        category: "Location",
                        subCategory: "AllowedLocation",
                        messageKey: "PCal_Loc_CategoryUpdatedLog",
                        args: new object[] { coloredTitle },
                        notificationType: "Info",
                        actorAdmin: actorAdmin
                    );

                    return true;
                },
                sourceLocation: "GeoLocationService.UpdatePersonnelCategoryTitleAsync");

            return authorized && success;
        }

        // ذخیره مکان مجاز جدید یا ویرایش مشخصات مکان موجود همراه با راستی‌آزمایی مجوز ManageLocations
        public async Task<bool> SaveOrUpdateAllowedLocationAsync(
            int? editingId,
            string name,
            double latitude,
            double longitude,
            int radiusMeters,
            bool isActive,
            int? mainCatId,
            int? sub1CatId,
            int? sub2CatId,
            int? actorAdminId = null)
        {
            // اجرای ایمن عملیات ثبت یا ویرایش مکان در اسکوپ ایزوله پس از تایید مجوز ManageLocations
            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.ManageLocations,
                async (db, _) =>
                {
                    // حالت اول: ویرایش مشخصات و محدوده یک مکان جغرافیایی موجود
                    if (editingId.HasValue && editingId.Value > 0)
                    {
                        var existing = await db.AllowedLocations.FirstOrDefaultAsync(l => l.Id == editingId.Value);
                        if (existing == null) return false;

                        // به‌روزرسانی نام، مختصات مرکز، شعاع مجاز، وضعیت فعال و محدودیت دسته‌بندی‌ها
                        existing.Name = name;
                        existing.Latitude = latitude;
                        existing.Longitude = longitude;
                        existing.RadiusMeters = radiusMeters;
                        existing.IsActive = isActive;
                        existing.AllowedMainCategoryId = mainCatId;
                        existing.AllowedSubCategory1Id = sub1CatId;
                        existing.AllowedSubCategory2Id = sub2CatId;

                        db.AllowedLocations.Update(existing);
                    }
                    // حالت دوم: ایجاد یک مکان جغرافیایی مجاز جدید در دیتابیس
                    else
                    {
                        db.AllowedLocations.Add(new AllowedLocation
                        {
                            Name = name,
                            Latitude = latitude,
                            Longitude = longitude,
                            RadiusMeters = radiusMeters,
                            IsActive = isActive,
                            AllowedMainCategoryId = mainCatId,
                            AllowedSubCategory1Id = sub1CatId,
                            AllowedSubCategory2Id = sub2CatId
                        });
                    }

                    // ذخیره نهایی تغییرات مکان در دیتابیس
                    await db.SaveChangesAsync();
                    return true;
                },
                sourceLocation: "GeoLocationService.SaveOrUpdateAllowedLocationAsync");

            return authorized && success;
        }

        // حذف قطعی یک مکان مجاز از دیتابیس همراه با راستی‌آزمایی مجوز ManageLocations در کلاس پایه
        public async Task<bool> DeleteAllowedLocationAsync(int locationId, int? actorAdminId = null)
        {
            // اجرای عملیات حذف مکان تنها پس از تایید سطح دسترسی مدیر در دیتابیس
            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.ManageLocations,
                async (db, _) =>
                {
                    // جستجوی مکان هدف بر اساس شناسه
                    var loc = await db.AllowedLocations.FirstOrDefaultAsync(l => l.Id == locationId);
                    if (loc == null) return false;

                    // حذف مکان از جدول مکان‌های مجاز و ذخیره تراکنش
                    db.AllowedLocations.Remove(loc);
                    await db.SaveChangesAsync();
                    return true;
                },
                sourceLocation: "GeoLocationService.DeleteAllowedLocationAsync");

            return authorized && success;
        }

        // حذف قطعی یک دسته‌بندی و پاکسازی ارجاع‌های آن از پرونده‌های پرسنل همراه با تایید مجوز ManageLocations
        public async Task<bool> DeletePersonnelCategoryAsync(int categoryId, int? actorAdminId = null)
        {
            // اجرای ایمن حذف دسته‌بندی و پاکسازی پرونده‌های متصل پس از تایید مجوز ManageLocations
            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.ManageLocations,
                async (db, _) =>
                {
                    // جستجوی دسته‌بندی هدف بر اساس شناسه
                    var cat = await db.PersonelCategorys.FirstOrDefaultAsync(c => c.Id == categoryId);
                    if (cat == null) return false;

                    // واکشی تمام پرسنلی که به این دسته‌بندی متصل هستند جهت آزادسازی ارجاع آن‌ها
                    var relatedEmps = await db.Employees
                        .Where(e => e.MainCategoryId == cat.Id || e.SubCategory1Id == cat.Id || e.SubCategory2Id == cat.Id)
                        .ToListAsync();

                    // پاکسازی شناسه دسته‌بندی حذف‌شده از سطوح مربوطه در پرونده پرسنل
                    foreach (var e in relatedEmps)
                    {
                        if (e.MainCategoryId == cat.Id) e.MainCategoryId = null;
                        if (e.SubCategory1Id == cat.Id) e.SubCategory1Id = null;
                        if (e.SubCategory2Id == cat.Id) e.SubCategory2Id = null;
                    }

                    // حذف دسته‌بندی از جدول و ذخیره نهایی تغییرات
                    db.PersonelCategorys.Remove(cat);
                    await db.SaveChangesAsync();
                    return true;
                },
                sourceLocation: "GeoLocationService.DeletePersonnelCategoryAsync");

            return authorized && success;
        }
    }
}
