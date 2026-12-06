using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models.Calendar;
using System;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل صفحه‌بندی جداول همراه با قابلیت نمایش همه و مرتب‌سازی صعودی/نزولی الفبا و تاریخ
    public partial class TablePagination : ComponentBase
    {
        // تعداد کل رکوردهای لیست جهت محاسبه تعداد صفحات
        [Parameter] public int TotalItems { get; set; }

        // تعداد رکورد مجاز در هر صفحه (پیش‌فرض ۲۰ مورد)
        [Parameter] public int PageSize { get; set; } = 20;

        // شماره صفحه فعلی با قابلیت بایند دوطرفه به کامپوننت والد
        [Parameter] public int CurrentPage { get; set; } = 1;
        [Parameter] public EventCallback<int> CurrentPageChanged { get; set; }

        // فعال‌سازی نوار مرتب‌سازی (حروف الفبا / تاریخ) و دکمه نمایش همه در جداول مدیریتی
        [Parameter] public bool EnableSortingAndShowAll { get; set; } = false;

        // وضعیت حالت نمایش همه رکوردها بدون صفحه‌بندی (بایند دوطرفه)
        [Parameter] public bool ShowAll { get; set; } = false;
        [Parameter] public EventCallback<bool> ShowAllChanged { get; set; }

        // فیلد معیار مرتب‌سازی جدول: "Name" (حروف الفبا) یا "Date" (تاریخ شروع به کار / ثبت‌نام)
        [Parameter] public string SortBy { get; set; } = "Name";
        [Parameter] public EventCallback<string> SortByChanged { get; set; }

        // جهت مرتب‌سازی جدول: true برای صعودی و false برای نزولی
        [Parameter] public bool SortAscending { get; set; } = true;
        [Parameter] public EventCallback<bool> SortAscendingChanged { get; set; }

        // نمونه موتور تقویم و مترجم فعال جهت ترجمه متون و دکمه‌های ناوبری
        [Parameter] public PCalendar CalendarManager { get; set; } = new();

        // محاسبه تعداد کل صفحات (در حالت نمایش همه برابر با ۱ صفحه است)
        protected int TotalPages => ShowAll ? 1 : Math.Max(1, (int)Math.Ceiling(TotalItems / (double)Math.Max(1, PageSize)));

        // محدود کردن شماره صفحه فعلی در بازه معتبر بین ۱ تا کل صفحات
        protected int SafeCurrentPage => Math.Clamp(CurrentPage, 1, TotalPages);

        // تغییر شماره صفحه فعلی و ارسال رویداد به‌روزرسانی به کامپوننت والد
        protected async Task ChangePageAsync(int targetPage)
        {
            int clamped = Math.Clamp(targetPage, 1, TotalPages);
            if (clamped != CurrentPage)
            {
                CurrentPage = clamped;
                await CurrentPageChanged.InvokeAsync(clamped);
            }
        }

        // تغییر وضعیت بین حالت صفحه‌بندی (مثلاً ۲۰ تایی) و نمایش یکجای تمام رکوردها
        protected async Task ToggleShowAllAsync(bool showAllValue)
        {
            ShowAll = showAllValue;
            CurrentPage = 1;
            await ShowAllChanged.InvokeAsync(showAllValue);
            await CurrentPageChanged.InvokeAsync(1);
        }

        // تغییر معیار مرتب‌سازی (حروف الفبا یا تاریخ) و بازگشت به صفحه اول
        protected async Task ChangeSortByAsync(string newSortBy)
        {
            SortBy = newSortBy;
            CurrentPage = 1;
            await SortByChanged.InvokeAsync(newSortBy);
            await CurrentPageChanged.InvokeAsync(1);
        }

        // معکوس کردن جهت مرتب‌سازی بین صعودی و نزولی و بازگشت به صفحه اول
        protected async Task ToggleSortDirectionAsync()
        {
            SortAscending = !SortAscending;
            CurrentPage = 1;
            await SortAscendingChanged.InvokeAsync(SortAscending);
            await CurrentPageChanged.InvokeAsync(1);
        }
    }
}
