using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using sqlite_web.Components.Models.Calendar;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل مدیریت روزهای تعطیل خاص تقویم همراه با نوار اسکرول روزهای ماه و صفحه‌بندی
    public partial class SpecialHolidaysModal : ComponentBase
    {
        // تزریق سرویس جاوااسکریپت جهت حرکت نرم نوار اسکرول روزهای ماه با دکمه‌های فلش
        [Inject] public IJSRuntime JSRuntime { get; set; } = default!;

        // پارامتر کنترل باز یا بسته بودن مودال روزهای تعطیل خاص
        [Parameter] public bool Show { get; set; }
        [Parameter] public EventCallback<bool> ShowChanged { get; set; }

        // لیست تاریخ‌های تعطیل خاص انتخاب‌شده با فرمت استاندارد میلادی yyyy-MM-dd
        [Parameter] public List<string> SelectedHolidays { get; set; } = new();
        [Parameter] public EventCallback<List<string>> SelectedHolidaysChanged { get; set; }

        // زبان فعال و نمونه موتور تقویم پویا
        [Parameter] public string CurrentLanguage { get; set; } = "fa";
        [Parameter] public PCalendar CalendarManager { get; set; } = new();
        // متغیرهای فیلتر جدول روزهای تعطیل ثبت‌شده (همه -> سال -> ماه)
        protected string FilterYear { get; set; } = "ALL";
        protected string FilterMonth { get; set; } = "ALL";

        // متغیرهای صفحه‌بندی لیست فیلترشده روزهای تعطیل (۶ مورد در هر صفحه)
        protected int CurrentPage { get; set; } = 1;
        protected const int PageSize = 6;

        // استخراج لیست سال‌های یکتای موجود در روزهای تعطیل ثبت‌شده بر اساس تقویم فعال
        protected List<string> AvailableFilterYears
        {
            get
            {
                var years = new HashSet<string>();
                foreach (var iso in SelectedHolidays)
                {
                    if (DateTime.TryParse(iso, out DateTime dt))
                    {
                        string formatted = CalendarManager.GetDynamicFormattedDate(dt);
                        var parts = formatted.Split('/');
                        if (parts.Length >= 1 && !string.IsNullOrWhiteSpace(parts[0]))
                            years.Add(parts[0]);
                    }
                }
                return years.OrderByDescending(y => y).ToList();
            }
        }

        // فیلتر کردن لیست روزهای تعطیل ثبت‌شده بر اساس سال و ماه انتخاب‌شده در بالای جدول
        protected List<string> FilteredRegisteredHolidays
        {
            get
            {
                var result = new List<string>();
                foreach (var iso in SelectedHolidays)
                {
                    if (!DateTime.TryParse(iso, out DateTime dt)) continue;

                    string formatted = CalendarManager.GetDynamicFormattedDate(dt);
                    var parts = formatted.Split('/');
                    string itemYear = parts.Length >= 1 ? parts[0] : string.Empty;
                    string itemMonth = parts.Length >= 2 ? parts[1] : string.Empty;

                    if (FilterYear != "ALL" && itemYear != FilterYear) continue;
                    if (FilterYear != "ALL" && FilterMonth != "ALL" && itemMonth != FilterMonth) continue;

                    result.Add(iso);
                }
                return result;
            }
        }

        // استخراج ۶ آیتم صفحه جاری از لیست فیلترشده روزهای تعطیل
        protected IEnumerable<string> PagedHolidays
        {
            get
            {
                int totalFilteredPages = Math.Max(1, (int)Math.Ceiling(FilteredRegisteredHolidays.Count / (double)PageSize));
                int safePage = Math.Clamp(CurrentPage, 1, totalFilteredPages);
                return FilteredRegisteredHolidays.Skip((safePage - 1) * PageSize).Take(PageSize);
            }
        }

        // تغییر فیلتر سال بالای جدول، بازنشانی ماه به حالت همه و برگشت صفحه‌بندی به صفحه اول
        protected void OnTableFilterYearChanged(ChangeEventArgs e)
        {
            FilterYear = e.Value?.ToString() ?? "ALL";
            FilterMonth = "ALL";
            CurrentPage = 1;
        }

        // تغییر فیلتر ماه بالای جدول و برگشت صفحه‌بندی به صفحه اول
        protected void OnTableFilterMonthChanged(ChangeEventArgs e)
        {
            FilterMonth = e.Value?.ToString() ?? "ALL";
            CurrentPage = 1;
        }

        // سال، ماه و روز انتخاب‌شده در سلکتورهای تقویم
        protected string SelYear { get; set; } = string.Empty;
        protected string SelMonth { get; set; } = string.Empty;
        protected string SelDay { get; set; } = string.Empty;

        // دریافت تعداد روزهای واقعی ماه انتخاب‌شده از تقویم مرکزی
        protected int GetMaxDaysInSelectedMonth() =>
            CalendarManager.GetDaysInMonthDynamic(SelYear, SelMonth);


        // دریافت نام روز هفته برای هر روز ماه از تقویم مرکزی
        protected string GetDayNameForMonthDay(int dayNumber) =>
            CalendarManager.GetDayNameForMonthDay(SelYear, SelMonth, dayNumber);

        // قالب‌بندی نام روز هفته و تاریخ برای نمایش در جدول روزهای تعطیل ثبت‌شده
        protected string FormatRegisteredHolidayRow(string isoDate)
        {
            if (DateTime.TryParse(isoDate, out DateTime dt))
            {
                return $"{CalendarManager.GetDynamicDayName(dt)} - {CalendarManager.GetDynamicFormattedDate(dt)}";
            }
            return isoDate;
        }

        // محاسبه تعداد کل صفحات لیست روزهای تعطیل
        protected int TotalPages => Math.Max(1, (int)Math.Ceiling(SelectedHolidays.Count / (double)PageSize));

        // نگهداری وضعیت قبلی نمایش مودال برای تشخیص لحظه باز شدن جدید
        private bool _wasShown = false;

        // بازنشانی فیلترها و همگام‌سازی تقویم در هر بار باز شدن مجدد مودال
        protected override void OnParametersSet()
        {
            if (Show && !_wasShown)
            {
                FilterYear = "ALL";
                FilterMonth = "ALL";
                CurrentPage = 1;
                SyncWithToday();
            }
            _wasShown = Show;
        }


        // همگام‌سازی سال، ماه و روز با تاریخ امروز در تقویم فعال
        protected void SyncWithToday()
        {
            if (CalendarManager == null) CalendarManager = new PCalendar();
            CalendarManager.SyncFormCalendarFields(DateTime.Today, DateTime.Today);
            SelYear = CalendarManager.ManualInYear ?? string.Empty;
            SelMonth = CalendarManager.ManualInMonth ?? string.Empty;
            SelDay = CalendarManager.ManualInDay ?? string.Empty;
        }      
        // تغییر سال و اصلاح خودکار روز در صورت عبور از سقف روزهای آن ماه (مثلاً روز ۳۰ اسفند)
        protected void OnYearChanged(ChangeEventArgs e)
        {
            SelYear = e.Value?.ToString() ?? SelYear;
            ClampSelectedDay();
        }

        // تغییر ماه و اصلاح خودکار روز در صورت عبور از سقف روزهای ماه جدید
        protected void OnMonthChanged(ChangeEventArgs e)
        {
            SelMonth = e.Value?.ToString() ?? SelMonth;
            ClampSelectedDay();
        }

        // محدود کردن مقدار روز انتخاب‌شده به حداکثر روزهای مجاز ماه جاری
        private void ClampSelectedDay()
        {
            int maxDays = GetMaxDaysInSelectedMonth();
            if (int.TryParse(SelDay, out int d) && d > maxDays)
            {
                SelDay = maxDays.ToString("D2");
            }
        }

        // تبدیل تاریخ انتخاب‌شده در سال و ماه جاری به فرمت میلادی yyyy-MM-dd
        protected string GetIsoDateForDay(int dayNumber)
        {
            int maxDays = GetMaxDaysInSelectedMonth();
            int safeDay = Math.Clamp(dayNumber, 1, maxDays);
            DateTime dt = CalendarManager.ParseFormFieldsToDateTime(SelYear, SelMonth, safeDay.ToString("D2"), "12:00");
            return dt.ToString("yyyy-MM-dd");
        }

        // افزودن یا حذف سریع یک روز با کلیک روی آن در نوار اسکرول روزهای ماه
        protected async Task ToggleDayInStripAsync(int dayNumber)
        {
            SelDay = dayNumber.ToString("D2");
            string iso = GetIsoDateForDay(dayNumber);

            if (SelectedHolidays.Contains(iso))
            {
                SelectedHolidays.Remove(iso);
            }
            else
            {
                SelectedHolidays.Add(iso);
                SelectedHolidays.Sort();
            }

            CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
                       await SelectedHolidaysChanged.InvokeAsync(new List<string>(SelectedHolidays));
        }

        // افزودن تاریخ انتخاب‌شده از سلکتورهای بالا به لیست روزهای تعطیل
        protected async Task AddSelectedDateAsync()
        {
            ClampSelectedDay();
            int dayNum = int.TryParse(SelDay, out int d) ? d : 1;
            string iso = GetIsoDateForDay(dayNum);

            if (!SelectedHolidays.Contains(iso))
            {
                SelectedHolidays.Add(iso);
                SelectedHolidays.Sort();
                           await SelectedHolidaysChanged.InvokeAsync(new List<string>(SelectedHolidays));
            }
        }

        // حذف یک تاریخ خاص از لیست روزهای تعطیل ثبت‌شده
        protected async Task RemoveHolidayAsync(string isoDate)
        {
            SelectedHolidays.Remove(isoDate);
            CurrentPage = Math.Clamp(CurrentPage, 1, TotalPages);
                       await SelectedHolidaysChanged.InvokeAsync(new List<string>(SelectedHolidays));
        }

        // جابه‌جایی نوار اسکرول روزهای ماه به چپ یا راست با دکمه‌های فلش
        protected async Task ScrollDaysStripAsync(int direction)
        {
            try
            {
                await JSRuntime.InvokeVoidAsync("eval", $"var el = document.getElementById('holidayDaysStrip'); if(el) el.scrollBy({{ left: {direction * 180}, behavior: 'smooth' }});");
            }
            catch { }
        }

        // تغییر صفحه در لیست صفحه‌بندی‌شده روزهای تعطیل
        protected void GoToPage(int page)
        {
            CurrentPage = Math.Clamp(page, 1, TotalPages);
        }

        // بستن پنجره مودال روزهای تعطیل خاص
        protected async Task CloseModalAsync()
        {
            Show = false;
            await ShowChanged.InvokeAsync(false);
        }
    }
}
