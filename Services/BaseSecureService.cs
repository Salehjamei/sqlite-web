using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Admin;
using sqlite_web.Components.Models.Calendar;
using System;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace sqlite_web.Services
{
    // انواع مجوزهای امنیتی و عملیاتی قابل کنترل در تمامی سرویس‌های سیستم
    public enum AdminPermissionType
    {
        AnyAuthorizedAdmin, // هر مدیر دارای نشست معتبر و فعال
        AddEmployee,        // مجوز ثبت پرسنل جدید
        EditEmployee,       // مجوز ویرایش پرسنل و اصلاح ترددها / ماهنامه
        DeleteEmployee,     // مجوز حذف پرسنل یا حذف تردد
        ViewLocationMap,    // مجوز مشاهده نقشه و موقعیت مکانی
        ManageLocations,    // مجوز مدیریت مکان‌ها و دسته‌بندی‌ها
        SuperAdminOnly,      // انحصاری مدیر ارشد سیستم (SuperAdmin)
    RootSuperAdminOnly  // انحصاری سوپر ادمین ریشه (دارای دسترسی به کل دسته‌های اصلی)

    }

    // کلاس پایه مرکزی جهت اسکوپ دیتابیس، بررسی سطوح دسترسی، ثبت اعلان‌ها و ثبت خطاها در کل سرویس‌ها
    public abstract class BaseSecureService
    {
        protected readonly IServiceScopeFactory _scopeFactory;
        protected readonly NotificationLogService _notificationLogService;
        protected readonly SystemErrorLoggerService _errorLogger;

        // سازنده مرکزی جهت تزریق کارخانه اسکوپ دیتابیس، سرویس اعلانات و سرویس ثبت خطاها
        protected BaseSecureService(
            IServiceScopeFactory scopeFactory,
            NotificationLogService notificationLogService,
            SystemErrorLoggerService errorLogger)
        {
            _scopeFactory = scopeFactory;
            _notificationLogService = notificationLogService;
            _errorLogger = errorLogger;
        }

        // بررسی اصالت نشست، وضعیت اعتبار حساب و تطابق مجوز مدیر با سطح دسترسی مورد نیاز
        protected async Task<AdminUser?> AuthorizeAdminAsync(
            AppDbContext db,
            int? adminId,
            AdminPermissionType requiredPermission = AdminPermissionType.AnyAuthorizedAdmin)
        {
            if (!adminId.HasValue || adminId.Value <= 0)
                return null;

            var admin = await db.Admins
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == adminId.Value);

            // عدم پذیرش درخواست برای حساب‌های مسدود، توکن‌های ابطال‌شده یا نشست‌های منقضی
            if (admin == null || admin.IsFrozen || admin.IsTokenStopped)
                return null;

            if (admin.TokenExpireTime.HasValue && admin.TokenExpireTime.Value <= DateTime.Now)
                return null;

            // تفکیک دسترسی سوپر ادمین ریشه (تمام دسته‌های اصلی) از سوپر ادمین شعبه (یک دسته اصلی)
            if (admin.IsSuperAdmin)
            {
                if (requiredPermission == AdminPermissionType.RootSuperAdminOnly)
                    return admin.AssignedMainCategoryId == null ? admin : null;

                return admin;
            }

            // محدودسازی مدیران فاقد مجوز مدیریتی (اپراتورهای کیوسک) از اجرای عملیات پنل مدیریت
            if (admin.IsKioskOnlyAdmin)
                return null;

            // تطبیق مجوز عملیاتی مدیر با سطح دسترسی درخواستی
            bool isAllowed = requiredPermission switch
            {
                AdminPermissionType.AnyAuthorizedAdmin => true,
                AdminPermissionType.AddEmployee => admin.CanAddEmployee,
                AdminPermissionType.EditEmployee => admin.CanEditEmployee,
                AdminPermissionType.DeleteEmployee => admin.CanDeleteEmployee,
                AdminPermissionType.ViewLocationMap => admin.CanViewLocationMap,
                AdminPermissionType.ManageLocations => admin.CanManageLocations,
                AdminPermissionType.SuperAdminOnly => false,
                AdminPermissionType.RootSuperAdminOnly => false,
                _ => false
            };

            return isAllowed ? admin : null;
        }

        // بررسی مجاز بودن دسترسی مدیر به داده‌ها و عملیات یک دسته اصلی (شعبه) مشخص
        protected bool CanAdminAccessBranch(AdminUser? admin, int? targetMainCategoryId)
        {
            if (admin == null)
                return false;

            // سوپر ادمین ریشه به تمامی دسته‌های اصلی سیستم دسترسی کامل دارد
            if (admin.IsSuperAdmin && admin.AssignedMainCategoryId == null)
                return true;

            // سایر مدیران و سوپر ادمین‌های شعبه تنها به دسته اصلی اختصاص‌یافته به خود مجاز هستند
            if (!admin.AssignedMainCategoryId.HasValue)
                return false;

            return targetMainCategoryId == admin.AssignedMainCategoryId.Value;
        }


        // متد کمکی برای اجرای ایزوله عملیات دیتابیسی همراه با کنترل دسترسی و ثبت خودکار خطا در سرور
        protected async Task<(bool Authorized, TResult? Data)> ExecuteAuthorizedAsync<TResult>(
            int? adminId,
            AdminPermissionType requiredPermission,
            Func<AppDbContext, AdminUser, Task<TResult>> action,
            string sourceLocation = "BaseSecureService")
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var verifiedAdmin = await AuthorizeAdminAsync(db, adminId, requiredPermission);
                if (verifiedAdmin == null)
                    return (false, default);

                var result = await action(db, verifiedAdmin);
                return (true, result);
            }
            catch (Exception ex)
            {
                await _errorLogger.LogBackendErrorAsync(sourceLocation, ex, adminId);
                return (false, default);
            }
        }

        // متد مرکزی ثبت اعلان چندزبانه از طریق NotificationLogService و به‌روزرسانی خودکار شمارنده هدر
        protected async Task LogNotificationAsync(
            string category,
            string subCategory,
            string messageKey,
            object[]? args,
            string notificationType,
            AdminUser? actorAdmin,
            Employee? targetEmployee = null,
            DateTime? eventDateTime = null)
        {
            var pCal = new PCalendar { CurrentLanguage = "fa" };
            string template = pCal.Translate(messageKey);
            string formatted = (args != null && args.Length > 0) ? string.Format(template, args) : template;
            string cleanMessage = Regex.Replace(formatted, "<.*?>", string.Empty);
            DateTime now = DateTime.Now;

            await _notificationLogService.AddLogAsync(new AdminNotificationLog
            {
                Category = category,
                SubCategory = subCategory,
                MessageKey = messageKey,
                MessageArgs = (args != null && args.Length > 0) ? JsonSerializer.Serialize(args) : null,
                Message = cleanMessage,
                NotificationType = notificationType,
                CreatedAt = now,
                CreatedDate = now.ToString("yyyy-MM-dd"),
                CreatedTime = now.ToString("HH:mm:ss"),
                EventDate = eventDateTime?.ToString("yyyy-MM-dd"),
                EventTime = eventDateTime?.ToString("HH:mm:ss"),
                AdminId = actorAdmin?.Id,
                AdminUsername = actorAdmin?.Username ?? "System",
                EmployeeId = targetEmployee?.Id,
                EmployeeFullName = targetEmployee?.FullName ?? "-",
                EmployeePersonnelCode = targetEmployee?.PersonnelCode ?? "-",
                EmployeePhone = targetEmployee?.Phone ?? "-"
            });

            // به‌روزرسانی آنی تعداد اعلان‌های خوانده‌نشده در هدر برنامه
            await _notificationLogService.RefreshUnreadCountAsync();
        }
    }
}

