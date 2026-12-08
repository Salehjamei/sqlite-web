using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول نمایش بنر اعلان شیشه‌ای چندزبانه و ثبت ایزوله رویدادها در تاریخچه اعلانات سرور
    public partial class ToastNotification : ComponentBase, IDisposable
    {
        // تزریق سرویس مرکزی و ایزوله تاریخچه اعلانات به جای DbContext مستقیم جهت جلوگیری از خطای هم‌زمانی
        [Inject] public NotificationLogService NotificationSvc { get; set; } = default!;

        // تزریق سرویس لاگر مرکزی جهت ثبت خطاهای احتمالی در فرآیند ذخیره‌سازی اعلان
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;

        [Parameter] public List<AppBaseComponent.ToastItemModel> Items { get; set; } = new();
        [Parameter] public bool Show { get; set; }
        [Parameter] public EventCallback<bool> ShowChanged { get; set; }
        [Parameter] public string MessageKey { get; set; } = string.Empty;
        [Parameter] public object[]? MessageArgs { get; set; }
        [Parameter] public string Message { get; set; } = string.Empty;
        [Parameter] public bool IsError { get; set; } = false;
        [Parameter] public string CurrentLanguage { get; set; } = "fa";
        [Parameter] public PCalendar CalendarManager { get; set; } = new();
        [Parameter] public string Category { get; set; } = "General";
        [Parameter] public string SubCategory { get; set; } = "General";
        [Parameter] public string? EventDate { get; set; }
        [Parameter] public string? EventTime { get; set; }
        [Parameter] public int AutoCloseMilliseconds { get; set; } = 0;
        [Parameter] public bool SaveToDatabase { get; set; } = true;
        [Parameter] public int? AdminId { get; set; }
        [Parameter] public string AdminUsername { get; set; } = string.Empty;
        [Parameter] public Employee? TargetEmployee { get; set; }

        private Timer? _liveTimer;

        // بازسازی متن ترجمه‌شده و قالب‌بندی‌شده HTML برای هر آیتم اعلان در صف نمایش
        protected string GetItemHtmlMessage(AppBaseComponent.ToastItemModel item)
        {
            // در صورت وجود کلید ترجمه چندزبانه، متن قالب از دیکشنری واکشی و با آرگومان‌ها ترکیب می‌شود
            if (!string.IsNullOrEmpty(item.MessageKey))
            {
                var template = CalendarManager.Translate(item.MessageKey);
                return (item.MessageArgs != null && item.MessageArgs.Length > 0)
                    ? string.Format(template, item.MessageArgs)
                    : template;
            }
            return item.Message;
        }

        // پایش پارامترهای ورودی و ذخیره ایزوله اعلان‌های جدید در دیتابیس از طریق NotificationLogService
        protected override async Task OnParametersSetAsync()
        {
            if (Items != null && Items.Any())
            {
                // اطمینان از فعال بودن تایمر به‌روزرسانی زمان نسبی کارت‌های اعلان
                EnsureLiveTimerStarted();

                // بررسی فعال بودن ذخیره‌سازی در دیتابیس و وجود سرویس اعلانات
                if (SaveToDatabase && NotificationSvc != null)
                {
                    var unsavedItems = Items.Where(i => !i.IsSavedToDb).ToList();
                    foreach (var item in unsavedItems)
                    {
                        // علامت‌گذاری آیتم به عنوان ذخیره‌شده جهت جلوگیری از ثبت تکراری در رندرهای بعدی
                        item.IsSavedToDb = true;
                        try
                        {
                            string htmlMsg = GetItemHtmlMessage(item);
                            var serializedArgs = (item.MessageArgs != null && item.MessageArgs.Length > 0)
                                ? JsonSerializer.Serialize(item.MessageArgs)
                                : null;

                            // ارسال رکورد اعلان جدید به سرویس مرکزی اعلانات جهت ذخیره ایزوله در دیتابیس
                            await NotificationSvc.AddLogAsync(new AdminNotificationLog
                            {
                                Category = item.Category,
                                SubCategory = item.SubCategory,
                                MessageKey = item.MessageKey,
                                MessageArgs = serializedArgs,
                                Message = Regex.Replace(htmlMsg, "<.*?>", string.Empty),
                                NotificationType = item.IsError ? "Error" : "Success",
                                CreatedAt = item.ShownAt,
                                CreatedDate = item.ShownAt.ToString("yyyy-MM-dd"),
                                CreatedTime = item.ShownAt.ToString("HH:mm:ss"),
                                EventDate = item.EventDate,
                                EventTime = item.EventTime,
                                AdminId = AdminId,
                                AdminUsername = string.IsNullOrWhiteSpace(AdminUsername) ? "Kiosk / System" : AdminUsername,
                                EmployeeId = item.TargetEmployee?.Id,
                                EmployeeFullName = item.TargetEmployee?.FullName ?? "-",
                                EmployeePersonnelCode = item.TargetEmployee?.PersonnelCode ?? "-",
                                EmployeePhone = item.TargetEmployee?.Phone ?? "-"
                            });
                        }
                        catch (Exception ex)
                        {
                            // ثبت خطای احتمالی ذخیره‌سازی اعلان در سرویس لاگر مرکزی سرور
                            await ErrorLogger.LogBackendErrorAsync("ToastNotification.SaveLog", ex, AdminId, AdminUsername, item.TargetEmployee, CurrentLanguage);
                        }
                    }

                    // به‌روزرسانی آنی عدد نشانگر اعلانات خوانده‌نشده در هدر برنامه پس از ذخیره رکوردهای جدید
                    if (unsavedItems.Any())
                    {
                        await NotificationSvc.RefreshUnreadCountAsync();
                    }
                }
            }
        }

        // راه‌اندازی تایمر ۱۰ ثانیه‌ای جهت به‌روزرسانی زنده برچسب «چند دقیقه پیش» روی کارت‌های اعلان
        private void EnsureLiveTimerStarted()
        {
            if (_liveTimer != null) return;
            _liveTimer = new Timer(async _ =>
            {
                if (Items != null && Items.Any())
                    await InvokeAsync(StateHasChanged);
                else
                {
                    _liveTimer?.Dispose();
                    _liveTimer = null;
                }
            }, null, 10000, 10000);
        }

        // محاسبه ترکیبی زمان سپری‌شده از لحظه نمایش اعلان (روز، ساعت و دقیقه) متناسب با زبان فعال
        protected string GetRelativeTimeText(DateTime shownAt)
        {
            var diff = DateTime.Now - shownAt;
            if (diff.TotalMinutes < 1)
                return CalendarManager.Translate("PCal_MainHome_Now");

            var parts = new List<string>();

            if (diff.Days > 0)
                parts.Add($"{diff.Days} {CalendarManager.Translate("PCal_Time_DayUnit")}");

            if (diff.Hours > 0)
                parts.Add($"{diff.Hours} {CalendarManager.Translate("PCal_Time_HourUnit")}");

            if (diff.Minutes > 0)
                parts.Add($"{diff.Minutes} {CalendarManager.Translate("PCal_Time_MinuteUnit")}");

            string combined = string.Join(" ", parts);

            // قرارگیری پیشوند «منذ» در زبان عربی و پسوند «پیش / ago / önce» در سایر زبان‌ها
            if (CurrentLanguage == "ar")
                return $"{CalendarManager.Translate("PCal_Time_AgoSuffix")} {combined}";

            return $"{combined} {CalendarManager.Translate("PCal_Time_AgoSuffix")}";
        }

        // بستن دستی یک اعلان از صفحه و بالا رفتن خودکار کارت‌های زیرین
        protected async Task RemoveToastItemAsync(Guid itemId)
        {
            var item = Items?.FirstOrDefault(t => t.Id == itemId);
            if (item != null)
                Items!.Remove(item);

            if (Items == null || !Items.Any())
            {
                Show = false;
                _liveTimer?.Dispose();
                _liveTimer = null;
                await ShowChanged.InvokeAsync(false);
            }
        }

        // آزادسازی تایمر هنگام خروج از کامپوننت
        public void Dispose() => _liveTimer?.Dispose();
    }
}
