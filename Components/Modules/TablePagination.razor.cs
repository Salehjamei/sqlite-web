using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models.Calendar;
using System;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل صفحه‌بندی جداول با دکمه‌های قبلی، بعدی، ۴ صفحه اول، کادر عددی میانی و ۴ صفحه آخر
    public partial class TablePagination : ComponentBase
    {
        // تعداد کل آیتم‌های لیست جهت محاسبه تعداد صفحات
        [Parameter] public int TotalItems { get; set; }

        // تعداد آیتم مجاز در هر صفحه (پیش‌فرض ۱۲ مورد)
        [Parameter] public int PageSize { get; set; } = 12;

        // شماره صفحه فعلی به صورت بایند دوطرفه
        [Parameter] public int CurrentPage { get; set; } = 1;
        [Parameter] public EventCallback<int> CurrentPageChanged { get; set; }

        // نمونه موتور تقویم و مترجم فعال جهت ترجمه دکمه‌های قبلی و بعدی
        [Parameter] public PCalendar CalendarManager { get; set; } = new();

        // محاسبه تعداد کل صفحات بر اساس تعداد کل آیتم‌ها و ظرفیت هر صفحه
        protected int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)Math.Max(1, PageSize)));

        // اعتبارسنجی شماره صفحه فعلی در بازه مجاز
        protected int SafeCurrentPage => Math.Clamp(CurrentPage, 1, TotalPages);

        // تغییر شماره صفحه و اطلاع‌رسانی به کامپوننت والد
        protected async System.Threading.Tasks.Task ChangePageAsync(int targetPage)
        {
            int clamped = Math.Clamp(targetPage, 1, TotalPages);
            if (clamped != CurrentPage)
            {
                CurrentPage = clamped;
                await CurrentPageChanged.InvokeAsync(clamped);
            }
        }
    }
}
