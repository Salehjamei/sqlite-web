using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using sqlite_web.Components.Models;

namespace sqlite_web.Services
{
    // سرویس مرکزی و ایزوله مدیریت خواندن، علامت‌گذاری خوانده‌شده، ثبت و حذف تاریخچه اعلانات سرور
    public class NotificationLogService
    {
        // تزریق کارخانه ساخت اسکوپ دیتابیس جهت اجرای ایزوله کوئری‌ها بدون تداخل DbContext
        private readonly IServiceScopeFactory _scopeFactory;

        // تزریق سرویس ثبت خطاهای سیستمی در سرور جهت ثبت خطاهای احتمالی عملیات اعلانات
        private readonly SystemErrorLoggerService _errorLogger;

        public NotificationLogService(IServiceScopeFactory scopeFactory, SystemErrorLoggerService errorLogger)
        {
            _scopeFactory = scopeFactory;
            _errorLogger = errorLogger;
        }
        // نگهداری تعداد اعلان‌های خوانده‌نشده جهت نمایش در هدر
        public int UnreadCount { get; private set; }

        // رویداد اطلاع‌رسانی به هدر هنگام تغییر تعداد اعلان‌های خوانده‌نشده
        public event Action? OnUnreadCountChanged;

        // محاسبه تعداد اعلان‌های خوانده‌نشده از دیتابیس و به‌روزرسانی شمارنده
        public async Task<int> RefreshUnreadCountAsync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                UnreadCount = await db.AdminNotificationLogs.CountAsync(l => !l.IsReadBySuperAdmin);
                OnUnreadCountChanged?.Invoke();
                return UnreadCount;
            }
            catch
            {
                return UnreadCount;
            }
        }
        // افزودن یک رکورد اعلان جدید به جدول تاریخچه اعلانات سرور به صورت ایزوله
        public async Task AddLogAsync(AdminNotificationLog logEntry)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                db.AdminNotificationLogs.Add(logEntry);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                await _errorLogger.LogBackendErrorAsync("NotificationLogService.AddLogAsync", ex, logEntry.AdminId, logEntry.AdminUsername);
            }
        }

        // حذف تکی یک رکورد اعلان بر اساس شناسه از دیتابیس به صورت ایزوله
        public async Task<bool> DeleteSingleLogAsync(int logId, int? actorAdminId = null, string? actorAdminUsername = null, string currentLanguage = "fa")
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var item = await db.AdminNotificationLogs.FirstOrDefaultAsync(l => l.Id == logId);
                if (item == null) return false;

                db.AdminNotificationLogs.Remove(item);
                await db.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                await _errorLogger.LogBackendErrorAsync("NotificationLogService.DeleteSingleLogAsync", ex, actorAdminId, actorAdminUsername ?? "System", null, currentLanguage);
                return false;
            }
        }

        // پاکسازی کامل تمامی سوابق جدول تاریخچه اعلانات از دیتابیس به صورت ایزوله
        public async Task<bool> ClearAllLogsAsync(int? actorAdminId = null, string? actorAdminUsername = null, string currentLanguage = "fa")
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                db.AdminNotificationLogs.RemoveRange(db.AdminNotificationLogs);
                await db.SaveChangesAsync();
                return true;
            }
            catch (Exception ex)
            {
                await _errorLogger.LogBackendErrorAsync("NotificationLogService.ClearAllLogsAsync", ex, actorAdminId, actorAdminUsername ?? "System", null, currentLanguage);
                return false;
            }
        }
        // واکشی تمام اعلانات از دیتابیس بدون تغییر خودکار وضعیت خوانده‌شدن هنگام ورود به صفحه
        public async Task<List<AdminNotificationLog>> GetAllLogsAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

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
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var item = await db.AdminNotificationLogs.FirstOrDefaultAsync(l => l.Id == logId);
                if (item == null || item.IsReadBySuperAdmin) return false;

                item.IsReadBySuperAdmin = true;
                await db.SaveChangesAsync();
                return true;
            }
            catch
            {
                return false;
            }
        }

        // انتقال ۵۰ اعلان خوانده‌نشده جدید به وضعیت خوانده‌شده در دیتابیس
        public async Task<List<int>> MarkTop50AsReadAsync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var top50 = await db.AdminNotificationLogs
                    .Where(l => !l.IsReadBySuperAdmin)
                    .OrderByDescending(l => l.CreatedAt)
                    .Take(50)
                    .ToListAsync();

                if (!top50.Any()) return new List<int>();

                foreach (var item in top50)
                {
                    item.IsReadBySuperAdmin = true;
                }

                await db.SaveChangesAsync();
                return top50.Select(x => x.Id).ToList();
            }
            catch
            {
                return new List<int>();
            }
        }

    }
}
