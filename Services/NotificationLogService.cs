using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sqlite_web.Components.Models;

namespace sqlite_web.Services
{
    // سرویس مرکزی و ایزوله مدیریت خواندن، علامت‌گذاری خوانده‌شده، ثبت و حذف تاریخچه اعلانات سرور (متصل به کلاس پایه امنیتی)
    public class NotificationLogService : BaseSecureService
    {
        // سازنده سرویس و ارسال کارخانه ساخت اسکوپ دیتابیس و سرویس لاگر خطا به کلاس پایه امنیتی
        public NotificationLogService(
            IServiceScopeFactory scopeFactory,
            SystemErrorLoggerService errorLogger)
            : base(scopeFactory, null!, errorLogger)
        {
        }

        // نگهداری تعداد اعلان‌های خوانده‌نشده جهت نمایش در نشانگر هدر برنامه
        public int UnreadCount { get; private set; }

        // رویداد اطلاع‌رسانی به هدر هنگام تغییر تعداد اعلان‌های خوانده‌نشده
        public event Action? OnUnreadCountChanged;

        // محاسبه تعداد اعلان‌های خوانده‌نشده از دیتابیس و به‌روزرسانی شمارنده هدر
        public async Task<int> RefreshUnreadCountAsync()
        {
            try
            {
                // ایجاد اسکوپ مستقل دیتابیس جهت جلوگیری از تداخل هم‌زمانی DbContext
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // شمارش تمام رکوردهایی که هنوز توسط سوپر ادمین خوانده نشده‌اند
                UnreadCount = await db.AdminNotificationLogs.CountAsync(l => !l.IsReadBySuperAdmin);

                // فراخوانی رویداد به‌روزرسانی عدد روی زنگوله/نشانگر هدر برنامه
                OnUnreadCountChanged?.Invoke();

                // بازگرداندن تعداد به‌روزشده اعلان‌های خوانده‌نشده
                return UnreadCount;
            }
            catch
            {
                // بازگرداندن آخرین مقدار کش‌شده در صورت بروز خطای موقت دیتابیس
                return UnreadCount;
            }
        }

        // افزودن یک رکورد اعلان جدید به جدول تاریخچه اعلانات سرور به صورت ایزوله
        public async Task AddLogAsync(AdminNotificationLog logEntry)
        {
            try
            {
                // ایجاد اسکوپ مستقل دیتابیس جهت ذخیره بدون تداخل رکورد اعلان جدید
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // افزودن مدل اعلان جدید به مجموعه جدول اعلانات مدیریتی
                db.AdminNotificationLogs.Add(logEntry);

                // ذخیره نهایی رکورد در بانک اطلاعاتی SQLite
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // ثبت خطای احتمالی ذخیره‌سازی اعلان در سرویس لاگر مرکزی سرور
                await _errorLogger.LogBackendErrorAsync("NotificationLogService.AddLogAsync", ex, logEntry.AdminId, logEntry.AdminUsername);
            }
        }
        // حذف تکی یک رکورد اعلان بر اساس شناسه همراه با قفل انحصاری سوپر ادمین (SuperAdminOnly)
        public async Task<bool> DeleteSingleLogAsync(int logId, int? actorAdminId = null, string? actorAdminUsername = null, string currentLanguage = "fa")
        {
            // اجرای عملیات حذف تنها پس از راستی‌آزمایی سوپر ادمین بودن کاربر در کلاس پایه امنیتی
            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.SuperAdminOnly,
                async (db, _) =>
                {
                    // جستجوی رکورد اعلان مورد نظر بر اساس شناسه در دیتابیس
                    var item = await db.AdminNotificationLogs.FirstOrDefaultAsync(l => l.Id == logId);

                    // توقف عملیات در صورت یافت نشدن رکورد در دیتابیس
                    if (item == null) return false;

                    // حذف رکورد اعلان انتخاب‌شده از جدول دیتابیس
                    db.AdminNotificationLogs.Remove(item);

                    // ثبت نهایی تراکنش حذف در بانک اطلاعاتی
                    await db.SaveChangesAsync();
                    return true;
                },
                sourceLocation: "NotificationLogService.DeleteSingleLogAsync");

            // بازگرداندن نتیجه نهایی تنها در صورت تایید سطح دسترسی سوپر ادمین و موفقیت حذف
            return authorized && success;
        }

        // پاکسازی کامل تمامی سوابق جدول تاریخچه اعلانات همراه با قفل انحصاری سوپر ادمین (SuperAdminOnly)
        public async Task<bool> ClearAllLogsAsync(int? actorAdminId = null, string? actorAdminUsername = null, string currentLanguage = "fa")
        {
            // اجرای پاکسازی کامل لاگ‌ها تنها پس از راستی‌آزمایی سوپر ادمین بودن کاربر در کلاس پایه امنیتی
            var (authorized, success) = await ExecuteAuthorizedAsync(
                actorAdminId,
                AdminPermissionType.SuperAdminOnly,
                async (db, _) =>
                {
                    // حذف یکجای تمام رکوردهای موجود در جدول تاریخچه اعلانات مدیریتی
                    db.AdminNotificationLogs.RemoveRange(db.AdminNotificationLogs);

                    // ثبت نهایی پاکسازی در بانک اطلاعاتی
                    await db.SaveChangesAsync();
                    return true;
                },
                sourceLocation: "NotificationLogService.ClearAllLogsAsync");

            // بازگرداندن نتیجه نهایی تنها در صورت تایید مجوز سوپر ادمین و موفقیت عملیات
            return authorized && success;
        }

        // واکشی تمام اعلانات از دیتابیس بدون تغییر خودکار وضعیت خوانده‌شدن هنگام ورود به صفحه
        public async Task<List<AdminNotificationLog>> GetAllLogsAsync()
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت خواندن سریع و غیرقابل ردیابی تمام اعلانات
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // واکشی لیست کامل اعلانات به صورت AsNoTracking و مرتب‌سازی نزولی بر اساس زمان ایجاد
            return await db.AdminNotificationLogs
                .AsNoTracking()
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync();
        }

        // تغییر وضعیت تکی یک اعلان به خوانده‌شده در دیتابیس هنگام دیده شدن در اسکرول
        public async Task<bool> MarkSingleAsReadAsync(int logId)
        {
            try
            {
                // ایجاد اسکوپ مستقل دیتابیس جهت به‌روزرسانی وضعیت خوانده‌شدن اعلان
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // جستجوی رکورد اعلان بر اساس شناسه در دیتابیس
                var item = await db.AdminNotificationLogs.FirstOrDefaultAsync(l => l.Id == logId);

                // خروج بدون تغییر در صورت نبود رکورد یا خوانده‌شده بودن قبلی آن
                if (item == null || item.IsReadBySuperAdmin) return false;

                // تغییر وضعیت اعلان به خوانده‌شده توسط سوپر ادمین
                item.IsReadBySuperAdmin = true;

                // ذخیره تغییر وضعیت در دیتابیس
                await db.SaveChangesAsync();
                return true;
            }
            catch
            {
                // بازگرداندن false در صورت بروز خطا در به‌روزرسانی وضعیت
                return false;
            }
        }

        // انتقال ۵۰ اعلان خوانده‌نشده جدید به وضعیت خوانده‌شده در دیتابیس
        public async Task<List<int>> MarkTop50AsReadAsync()
        {
            try
            {
                // ایجاد اسکوپ مستقل دیتابیس جهت واکشی و به‌روزرسانی دسته‌ای ۵۰ اعلان جدید
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // انتخاب حداکثر ۵۰ اعلان خوانده‌نشده اخیر به ترتیب نزولی زمان
                var top50 = await db.AdminNotificationLogs
                    .Where(l => !l.IsReadBySuperAdmin)
                    .OrderByDescending(l => l.CreatedAt)
                    .Take(50)
                    .ToListAsync();

                // بازگرداندن لیست خالی در صورت نبود هیچ اعلان خوانده‌نشده‌ای
                if (!top50.Any()) return new List<int>();

                // علامت‌گذاری تمام رکوردهای انتخاب‌شده به عنوان خوانده‌شده توسط سوپر ادمین
                foreach (var item in top50)
                {
                    item.IsReadBySuperAdmin = true;
                }

                // ذخیره یکجای تغییرات در دیتابیس
                await db.SaveChangesAsync();

                // بازگرداندن لیست شناسه‌های اعلان‌هایی که وضعیت آن‌ها تغییر کرد
                return top50.Select(x => x.Id).ToList();
            }
            catch
            {
                // بازگرداندن لیست خالی در صورت بروز خطای دیتابیس
                return new List<int>();
            }
        }
    }
}
