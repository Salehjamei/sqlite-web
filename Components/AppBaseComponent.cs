using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace sqlite_web.Components
{
    // کلاس پایه مشترک تمام صفحات و ماژول‌ها جهت مدیریت زبان، تقویم، اعلان‌ها و همگام‌سازی وضعیت نشست
    public class AppBaseComponent : ComponentBase, IAsyncDisposable
    {
        // تزریق حافظه رمزنگاری‌شده مرورگر جهت ذخیره و بازیابی تنظیمات کلاینت
        [Inject] public ProtectedLocalStorage LocalStorage { get; set; } = default!;

        // تزریق سرویس وضعیت و امنیت مدیران در سطح کلاس پایه جهت پایش سراسری نشست
        [Inject] protected AdminStateService BaseAdminState { get; set; } = default!;

        // تزریق سرویس ناوبری جهت کنترل تغییر مسیرها و ورود مستقیم با آدرس
        [Inject] protected NavigationManager BaseNavManager { get; set; } = default!;

        // نمونه‌سازی واحد از موتور مدیریت تقویم و ترجمه چهارزبانه
        protected PCalendar CalendarManager { get; set; } = new();

        // نگهداری کد زبان فعال رابط کاربری
        protected string CurrentLanguage { get; set; } = "fa";

        // نگهداری آخرین وضعیت احراز هویت برای تشخیص تغییر واقعی سشن
        private bool _lastKnownAuthState = false;

        // راه‌اندازی شنوندگان تغییر مسیر و تغییر وضعیت نشست در لحظه ایجاد کامپوننت
        protected override void OnInitialized()
        {
            _lastKnownAuthState = BaseAdminState.IsAuthorized;
            BaseNavManager.LocationChanged += OnBaseLocationChanged;
            BaseAdminState.OnChange += OnBaseAdminStateChanged;
        }

        // پایش اعتبار نشست بلافاصله پس از جابه‌جایی صفحه یا باز کردن مستقیم لینک
        private async void OnBaseLocationChanged(object? sender, LocationChangedEventArgs e)
        {
            await ValidateSessionAcrossTabsAsync();
        }

        // به‌روزرسانی رابط کاربری صفحه هنگام تغییر وضعیت در سرویس مرکزی مدیران
        private async void OnBaseAdminStateChanged()
        {
            await InvokeAsync(StateHasChanged);
        }

        // راستی‌آزمایی زنده توکن نشست از دیتابیس و قفل یا هدایت خودکار صفحه در صورت ابطال نشست
        protected async Task<bool> ValidateSessionAcrossTabsAsync()
        {
            try
            {
                if (BaseNavManager.Uri.Contains("/login", StringComparison.OrdinalIgnoreCase))
                    return BaseAdminState.IsAuthorized;

                await BaseAdminState.CheckAccessAndRedirectAsync();

                if (_lastKnownAuthState != BaseAdminState.IsAuthorized)
                {
                    _lastKnownAuthState = BaseAdminState.IsAuthorized;
                    await InvokeAsync(StateHasChanged);
                }

                return BaseAdminState.IsAuthorized;
            }
            catch
            {
                return BaseAdminState.IsAuthorized;
            }
        }

        // بازیابی هم‌زمان تنظیمات زبان و نوع تقویم ذخیره‌شده از حافظه رمزنگاری‌شده مرورگر
        protected async Task LoadStoredLanguageAndCalendarAsync()
        {
            try
            {
                var calTypeResult = await LocalStorage.GetAsync<string>("SystemCalendarTypeSetting");
                if (calTypeResult.Success && !string.IsNullOrEmpty(calTypeResult.Value) && CalendarManager != null)
                {
                    CalendarManager.CalendarType = calTypeResult.Value;
                }
                else
                {
                    var calendarResult = await LocalStorage.GetAsync<bool>("UsePersianCalendarSetting");
                    if (calendarResult.Success && CalendarManager != null)
                    {
                        CalendarManager.UsePersianCalendar = calendarResult.Value;
                    }
                }

                var langResult = await LocalStorage.GetAsync<string>("SystemLanguageSetting");
                if (langResult.Success && !string.IsNullOrEmpty(langResult.Value))
                {
                    CurrentLanguage = langResult.Value;
                }
            }
            catch { }
        }

        // متغیرهای مشترک کنترل کامپوننت نمایش اعلان‌های شیشه‌ای در تمام صفحات
        protected bool showToast = false;
        protected bool isToastError = false;
        protected string toastCategory = "General";
        protected string toastSubCategory = "General";
        protected string toastMessageKey = string.Empty;
        protected object[]? toastMessageArgs = null;
        protected string toastMessage = string.Empty;
        protected string? toastEventDate = null;
        protected string? toastEventTime = null;
        protected Employee? toastTargetEmployee = null;

        // صدور اعلان چندزبانه و افزودن آن به ابتدای صف نمایش حداکثر ۳ تایی
        protected void TriggerToast(
            string category,
            string subCategory,
            string messageKey,
            object[]? args = null,
            bool isError = false,
            Employee? targetEmp = null,
            string? eventDate = null,
            string? eventTime = null)
        {
            ActiveToastList.Insert(0, new ToastItemModel
            {
                Category = category,
                SubCategory = subCategory,
                MessageKey = messageKey,
                MessageArgs = args,
                Message = string.Empty,
                IsError = isError,
                TargetEmployee = targetEmp,
                EventDate = eventDate,
                EventTime = eventTime,
                ShownAt = DateTime.Now
            });

            if (ActiveToastList.Count > 3)
            {
                ActiveToastList.RemoveAt(ActiveToastList.Count - 1);
            }

            toastCategory = category;
            toastSubCategory = subCategory;
            toastMessageKey = messageKey;
            toastMessageArgs = args;
            toastMessage = string.Empty;
            isToastError = isError;
            toastTargetEmployee = targetEmp;
            toastEventDate = eventDate;
            toastEventTime = eventTime;
            showToast = true;
        }

        // مدل نگهداری مشخصات هر اعلان در صف نمایش حداکثر ۳ تایی
        public class ToastItemModel
        {
            public Guid Id { get; set; } = Guid.NewGuid();
            public string Category { get; set; } = "General";
            public string SubCategory { get; set; } = "General";
            public string MessageKey { get; set; } = string.Empty;
            public object[]? MessageArgs { get; set; }
            public string Message { get; set; } = string.Empty;
            public string? EventDate { get; set; }
            public string? EventTime { get; set; }
            public bool IsError { get; set; } = false;
            public Employee? TargetEmployee { get; set; }
            public DateTime ShownAt { get; set; } = DateTime.Now;
            public bool IsSavedToDb { get; set; } = false;
        }

        // صف زنده اعلان‌های باز در صفحه
        protected List<ToastItemModel> ActiveToastList { get; set; } = new();

        // آزادسازی شنوندگان رویداد هنگام خروج یا بسته شدن کامپوننت
        public virtual ValueTask DisposeAsync()
        {
            BaseNavManager.LocationChanged -= OnBaseLocationChanged;
            BaseAdminState.OnChange -= OnBaseAdminStateChanged;
            return ValueTask.CompletedTask;
        }
    }
}
