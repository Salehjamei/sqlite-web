using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace sqlite_web.Components.Pages.Admin
{
    // صفحه بایگانی و مدیریت اسناد قطعی ثبت‌شده بر اساس مدیر ثبت‌کننده، نوع تقویم، سال و نام ماه
    public partial class FinalizedArchives : AppBaseComponent, IDisposable
    {
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public EmployeeFinancialService FinancialSvc { get; set; } = default!;
        [Inject] public NavigationManager NavManager { get; set; } = default!;
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;

        // فهرست کامل اسناد قطعی مجاز برای مدیر آنلاین
        protected List<EmployeeFinancialService.FinalizedArchiveRowDto> AllArchives { get; set; } = new();

        // متغیرهای فیلتر صفحه
        protected string SearchQuery { get; set; } = string.Empty;
        protected int FilterAdminId { get; set; } = 0;
        protected string FilterCalendarType { get; set; } = "ALL";
        protected int FilterYear { get; set; } = 0;
        protected int FilterMonth { get; set; } = 0;

        // متغیرهای کنترل نمایش پروفایل شیشه‌ای با کلیک روی کارمند یا مدیر ثبت‌کننده
        protected bool ShowProfileModal { get; set; } = false;
        protected string ProfileTargetType { get; set; } = "Employee";
        protected int? ProfileTargetId { get; set; }

        // لیست یکتای مدیران ثبت‌کننده موجود در اسناد جهت پر کردن سلکتور فیلتر مدیر
        protected List<(int Id, string Username)> DistinctApproverAdmins => AllArchives
            .Where(a => a.ApprovedByAdminId.HasValue)
            .GroupBy(a => a.ApprovedByAdminId!.Value)
            .Select(g => (Id: g.Key, Username: g.First().ApprovedByAdminUsername))
            .OrderBy(x => x.Username)
            .ToList();

        // لیست یکتای سال‌های ثبت‌شده متناسب با نوع تقویم انتخاب‌شده
        protected List<int> DistinctYears => AllArchives
            .Where(a => FilterCalendarType == "ALL" || a.CalendarType == FilterCalendarType)
            .Select(a => a.TargetYear)
            .Distinct()
            .OrderByDescending(y => y)
            .ToList();

        // لیست یکتای ماه‌های ثبت‌شده همراه با نام ترجمه‌شده ماه در همان تقویم ثبت‌شده
        protected List<(int Month, string Label)> DistinctMonths
        {
            get
            {
                var baseList = AllArchives
                    .Where(a => (FilterCalendarType == "ALL" || a.CalendarType == FilterCalendarType)
                             && (FilterYear == 0 || a.TargetYear == FilterYear))
                    .Select(a => new { a.TargetMonth, a.CalendarType })
                    .Distinct()
                    .OrderBy(x => x.TargetMonth)
                    .ToList();

                var result = new List<(int Month, string Label)>();
                foreach (var item in baseList.GroupBy(x => x.TargetMonth))
                {
                    int m = item.Key;
                    string calType = FilterCalendarType != "ALL"
                        ? FilterCalendarType
                        : item.First().CalendarType;

                    var tempCal = new PCalendar { CalendarType = calType, CurrentLanguage = CurrentLanguage };
                    string mName = tempCal.GetFormMonths().FirstOrDefault(x => int.Parse(x.Key) == m).Value ?? m.ToString("D2");
                    result.Add((m, $"{m:D2} - {mName}"));
                }
                return result;
            }
        }

        // اعمال هم‌زمان تمام فیلترهای مدیر ثبت‌کننده، نوع تقویم، سال، ماه و جستجو
        protected IEnumerable<EmployeeFinancialService.FinalizedArchiveRowDto> FilteredArchives
        {
            get
            {
                var q = AllArchives.AsEnumerable();

                if (FilterAdminId > 0)
                    q = q.Where(a => a.ApprovedByAdminId == FilterAdminId);

                if (FilterCalendarType != "ALL")
                    q = q.Where(a => a.CalendarType == FilterCalendarType);

                if (FilterYear > 0)
                    q = q.Where(a => a.TargetYear == FilterYear);

                if (FilterMonth > 0)
                    q = q.Where(a => a.TargetMonth == FilterMonth);

                if (!string.IsNullOrWhiteSpace(SearchQuery))
                {
                    string s = SearchQuery.Trim();
                    q = q.Where(a =>
                        a.EmployeeFullName.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                        a.EmployeePersonnelCode.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                        a.BranchPath.Contains(s, StringComparison.OrdinalIgnoreCase));
                }

                return q.OrderByDescending(a => a.UpdatedAt);
            }
        }

        // مقداردهی اولیه صفحه، همگام‌سازی زبان، احراز هویت و بارگذاری اسناد قطعی
        protected override async Task OnInitializedAsync()
        {
            AdminState.OnChange += HandleStateChanged;
            await AdminState.CheckAccessAndRedirectAsync();

            if (AdminState.IsAuthorized && !AdminState.isKioskOnlyAdmin)
            {
                await LoadArchivesAsync();
            }
        }


        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                await LoadStoredLanguageAndCalendarAsync();
                if (CalendarManager != null)
                    CalendarManager.CurrentLanguage = CurrentLanguage;
                await InvokeAsync(StateHasChanged);
            }
        }

        private async void HandleStateChanged()
        {
            await LoadStoredLanguageAndCalendarAsync();
            if (CalendarManager != null)
                CalendarManager.CurrentLanguage = CurrentLanguage;
            await InvokeAsync(StateHasChanged);
        }

        // واکشی اسناد قطعی از سرویس مالی
        protected async Task LoadArchivesAsync()
        {
            try
            {
                AllArchives = await FinancialSvc.GetAllFinalizedArchivesAsync(AdminState.CurrentOnlineAdmin?.Id);
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("FinalizedArchives.LoadArchivesAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // بازسازی نام ماه و سال سند دقیقاً بر اساس نوع تقویمی که سند با آن ثبت شده است
        protected string FormatArchiveMonthAndYear(EmployeeFinancialService.FinalizedArchiveRowDto item)
        {
            var archCal = new PCalendar
            {
                CalendarType = item.CalendarType,
                CurrentLanguage = CurrentLanguage
            };
            return archCal.GetDynamicMonthText(item.TargetYear, item.TargetMonth);
        }

        // استخراج عنوان ترجمه‌شده نوع تقویم ثبت‌شده روی سند
        protected string GetCalendarTypeTitle(string calendarType)
        {
            string key = calendarType switch
            {
                "Gregorian" => "PCal_CalType_Gregorian",
                "Hijri" => "PCal_CalType_Hijri",
                "Turkish" => "PCal_CalType_Turkish",
                _ => "PCal_CalType_Persian"
            };
            return CalendarManager.Translate(key);
        }

        // باز کردن مستقیم صفحه سند قطعی همراه با حفظ دقیق نوع تقویم ثبت‌شده روی سند
        protected void OpenFinalizedDocument(EmployeeFinancialService.FinalizedArchiveRowDto item)
        {
            NavManager.NavigateTo($"/admin/payroll-settlement/{item.EmployeeId}/{item.TargetYear}/{item.TargetMonth}?cal={item.CalendarType}");
        }


        // باز کردن پروفایل شیشه‌ای کارمند یا مدیر ثبت‌کننده
        protected void OpenEntityProfile(string type, int? id)
        {
            if (!id.HasValue || id.Value <= 0) return;
            ProfileTargetType = type;
            ProfileTargetId = id.Value;
            ShowProfileModal = true;
        }

        // پاکسازی تمام فیلترهای صفحه
        protected void ResetFilters()
        {
            SearchQuery = string.Empty;
            FilterAdminId = 0;
            FilterCalendarType = "ALL";
            FilterYear = 0;
            FilterMonth = 0;
        }

        public void Dispose()
        {
            AdminState.OnChange -= HandleStateChanged;
        }
    }
}
