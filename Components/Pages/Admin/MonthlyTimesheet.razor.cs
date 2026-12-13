using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using sqlite_web.Components.Models;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace sqlite_web.Components.Pages
{
    // صفحه مستقل ماهنامه جامع، ثبت کارکرد دستی روزانه، خروجی اکسل و چاپ
    public partial class MonthlyTimesheet : AppBaseComponent, IDisposable
    {
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;
        [Inject] public IJSRuntime JSRuntime { get; set; } = default!;
        // دریافت شناسه کارمند هنگام ورود مستقیم از جدول پرسنل یا کارنامه
        [Parameter] public int? InitialEmployeeId { get; set; }

        // نوع وضعیت انتخاب‌شده در مودال ثبت دستی/مرخصی ("Normal", "PaidLeave", "SickLeave", "UnpaidLeave")
        protected string SelectedDayStatusType { get; set; } = "Normal";

        // متغیرهای ویرایش سریع یک رکورد تردد خاص در زیرمنوی بازشونده روز
        protected int? EditingSubLogId { get; set; } = null;
        protected string EditSubLogIn { get; set; } = "07:00";
        protected string EditSubLogOut { get; set; } = "17:30";

        // لیست پرسنل و کارمند انتخاب‌شده برای مشاهده ماهنامه
        protected List<Employee> Employees { get; set; } = new();
        protected int SelectedEmployeeId { get; set; } = 0;

        // سال و ماه انتخاب‌شده در تقویم فعال سیستم
        protected string SelectedYear { get; set; } = string.Empty;
        protected string SelectedMonth { get; set; } = string.Empty;

        // نتیجه کامل ماهنامه محاسبه‌شده از سرویس پرسنل
        protected PersonnelService.EmployeeMonthlySheetResult? CurrentSheet { get; set; }

        // نگهداری تاریخ ردیفی که جزئیات ترددهای متعدد آن باز شده است
        protected DateTime? ExpandedLogsDate { get; set; }

        // متغیرهای مودال تعیین کارکرد دستی نهایی یک روز
        protected bool ShowOverrideModal { get; set; } = false;
        protected PersonnelService.MonthlyDaySheetItem? TargetOverrideDay { get; set; }
        protected string ManualRegInput { get; set; } = "00:00";
        protected string ManualOverInput { get; set; } = "00:00";
        protected string ManualNoteInput { get; set; } = string.Empty;

        protected bool canEditPerm => AdminState.isCurrentUserSuperAdmin || (AdminState.CurrentOnlineAdmin?.CanEditEmployee ?? false);

        // مقداردهی اولیه صفحه ماهنامه، احراز هویت ادمین و انتخاب کارمند هدف (از پارامتر آدرس یا اولین نفر لیست)
        protected override async Task OnInitializedAsync()
        {
            // اتصال به رویداد تغییر وضعیت مرکزی جهت همگام‌سازی لحظه‌ای زبان و تقویم
            AdminState.OnChange += HandleStateChanged;

            // بررسی اصالت سشن و سطح دسترسی ادمین آنلاین
            await AdminState.CheckAccessAndRedirectAsync();

            if (AdminState.IsAuthorized)
            {
                // بارگذاری آخرین قوانین ساعت کاری، تعطیلات و فرجه تاخیر از سرور
                await AdminState.LoadWorkSettingsAsync();

                // واکشی لیست کامل پرسنل از سرویس پرسنل
                Employees = await PersonnelSvc.GetEmployeesAsync(onlyVisibleInKiosk: false);

                // اگر شناسه کارمند از صفحه پنل یا کارنامه در URL ارسال شده باشد، همان کارمند انتخاب می‌شود
                if (InitialEmployeeId.HasValue && Employees.Any(e => e.Id == InitialEmployeeId.Value))
                {
                    SelectedEmployeeId = InitialEmployeeId.Value;
                }
                // در غیر این صورت اولین کارمند لیست به صورت پیش‌فرض انتخاب می‌شود
                else if (Employees.Any())
                {
                    SelectedEmployeeId = Employees.First().Id;
                }
            }
        }
        // تنظیم خودکار سال و ماه روی آخرین ماه حضور کارمند (و در صورت نبود تردد روی ماه جاری امروز)
        protected async Task SelectLatestAttendanceMonthForEmployeeAsync()
        {
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();

            DateTime targetBaseDate = DateTime.Today;
            if (SelectedEmployeeId > 0)
            {
                DateTime? latestAtt = await PersonnelSvc.GetLatestAttendanceDateAsync(SelectedEmployeeId);
                if (latestAtt.HasValue)
                {
                    targetBaseDate = latestAtt.Value;
                }
            }

            CalendarManager.SyncFormCalendarFields(targetBaseDate, targetBaseDate);
            SelectedYear = CalendarManager.ManualInYear ?? string.Empty;
            SelectedMonth = CalendarManager.ManualInMonth ?? string.Empty;
            ClampSelectedPeriodToEmployeeHireDate();
        }


        // ذخیره سال و ماه انتخاب‌شده توسط ادمین در حافظه مرورگر جهت ادامه کار در مراجعات بعدی
        protected async Task SaveSelectedPeriodToStorageAsync()
        {
            try
            {
                await LocalStorage.SetAsync("MonthlyTimesheet_LastYear", SelectedYear);
                await LocalStorage.SetAsync("MonthlyTimesheet_LastMonth", SelectedMonth);
            }
            catch { }
        }

        // بازیابی آخرین سال و ماه انتخاب‌شده ادمین یا انتخاب خودکار آخرین ماه حضور کارمند در اولین ورود
        protected async Task InitializePeriodForAdminAsync()
        {
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();

            bool hasSavedPeriod = false;
            try
            {
                var savedYear = await LocalStorage.GetAsync<string>("MonthlyTimesheet_LastYear");
                var savedMonth = await LocalStorage.GetAsync<string>("MonthlyTimesheet_LastMonth");

                if (savedYear.Success && !string.IsNullOrWhiteSpace(savedYear.Value) &&
                    savedMonth.Success && !string.IsNullOrWhiteSpace(savedMonth.Value))
                {
                    SelectedYear = savedYear.Value;
                    SelectedMonth = savedMonth.Value;
                    hasSavedPeriod = true;
                }
            }
            catch { }

            // در صورت نبود انتخاب قبلی از ادمین، صفحه روی آخرین ماه حضور کارمند (نزدیک‌ترین به امروز) باز می‌شود
            if (!hasSavedPeriod)
            {
                DateTime targetBaseDate = DateTime.Today;
                if (SelectedEmployeeId > 0)
                {
                    DateTime? latestAtt = await PersonnelSvc.GetLatestAttendanceDateAsync(SelectedEmployeeId);
                    if (latestAtt.HasValue)
                    {
                        targetBaseDate = latestAtt.Value;
                    }
                }

                CalendarManager.SyncFormCalendarFields(targetBaseDate, targetBaseDate);
                SelectedYear = CalendarManager.ManualInYear ?? string.Empty;
                SelectedMonth = CalendarManager.ManualInMonth ?? string.Empty;
            }

            // اطمینان از قرار داشتن دوره انتخاب‌شده در بازه مجاز تاریخ شروع به کار کارمند
            ClampSelectedPeriodToEmployeeHireDate();
        }
        // همگام‌سازی زبان و تقویم، بازیابی آخرین ماه کاری ادمین یا آخرین ماه حضور کارمند
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                // بازیابی زبان و نوع تقویم فعال از حافظه مرورگر کلاینت
                await LoadStoredLanguageAndCalendarAsync();
                if (CalendarManager != null)
                {
                    CalendarManager.CurrentLanguage = CurrentLanguage;
                }

                // بازیابی آخرین سال و ماه انتخاب‌شده ادمین یا تنظیم خودکار روی آخرین ماه حضور کارمند
                await InitializePeriodForAdminAsync();

                // واکشی و محاسبه کامل جدول روزهای ماهنامه برای دوره انتخاب‌شده
                await LoadMonthlySheetAsync();

                // بازرندر رابط کاربری جهت نمایش داده‌های بارگذاری‌شده
                await InvokeAsync(StateHasChanged);
            }
        }


        private async void HandleStateChanged()
        {
            await LoadStoredLanguageAndCalendarAsync();
            if (CalendarManager != null) CalendarManager.CurrentLanguage = CurrentLanguage;
            await LoadMonthlySheetAsync();
            await InvokeAsync(StateHasChanged);
        }

        public void Dispose()
        {
            AdminState.OnChange -= HandleStateChanged;
        }
        // واکشی و محاسبه جدول ماهنامه از سرویس پرسنل برای کارمند، سال و ماه انتخاب‌شده
        protected async Task LoadMonthlySheetAsync()
        {
            if (SelectedEmployeeId <= 0 || string.IsNullOrEmpty(SelectedYear) || string.IsNullOrEmpty(SelectedMonth))
                return;

            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            int y = int.Parse(SelectedYear);
            int m = int.Parse(SelectedMonth);

            CurrentSheet = await PersonnelSvc.GetEmployeeMonthlySheetAsync(
                employeeId: SelectedEmployeeId,
                targetYear: y,
                targetMonth: m,
                calManager: CalendarManager,
                settings: AdminState.CurrentSettings
            );
        }
        // نگهداری شناسه‌های ترددهای تیک‌خورده توسط ادمین در زیرمنوی روز
        protected HashSet<int> SelectedMergeLogIds { get; set; } = new();

        // ساعت شروع و پایان پیشنهادی و قابل ویرایش دستی برای ادغام موارد تیک‌خورده
        protected string MergePreviewInTime { get; set; } = "07:00";
        protected string MergePreviewOutTime { get; set; } = "17:30";

        // باز یا بسته کردن لیست تمام ورود و خروج‌های یک روز و پاکسازی تیک‌های قبلی
        protected void ToggleDayLogs(DateTime date)
        {
            SelectedMergeLogIds.Clear();
            EditingSubLogId = null;

            if (ExpandedLogsDate.HasValue && ExpandedLogsDate.Value.Date == date.Date)
                ExpandedLogsDate = null;
            else
                ExpandedLogsDate = date.Date;
        }

        // تغییر وضعیت تیک یک تردد و محاسبه خودکار کمترین ورود و بیشترین خروج بین موارد تیک‌خورده
        protected void ToggleMergeLogSelection(Attendance log, List<Attendance> allDayLogs, object? isCheckedObj)
        {
            if (!canEditPerm) return;
            bool isChecked = isCheckedObj is bool b && b;

            if (isChecked)
                SelectedMergeLogIds.Add(log.Id);
            else
                SelectedMergeLogIds.Remove(log.Id);

            // محاسبه خودکار شروع اولیه و پایان نهایی بین ترددهای تیک‌خورده به عنوان پیش‌نمایش
            var checkedLogs = allDayLogs.Where(l => SelectedMergeLogIds.Contains(l.Id) && l.ClockInTime.HasValue).ToList();
            if (checkedLogs.Count >= 2)
            {
                DateTime minIn = checkedLogs.Min(l => l.ClockInTime!.Value);
                DateTime maxOut = checkedLogs
                    .Where(l => l.ClockOutTime.HasValue)
                    .Select(l => l.ClockOutTime!.Value)
                    .DefaultIfEmpty(minIn)
                    .Max();

                MergePreviewInTime = minIn.ToString("HH:mm");
                MergePreviewOutTime = maxOut.ToString("HH:mm");
            }
        }

        // ثبت نهایی ادغام ترددهای تیک‌خورده با ساعت‌های تایید یا اصلاح‌شده توسط ادمین
        protected async Task ConfirmSelectiveMergeAsync(DateTime workDate)
        {
            if (!canEditPerm || SelectedMergeLogIds.Count < 2) return;

            if (DateTime.TryParse($"{workDate:yyyy-MM-dd} {MergePreviewInTime}", out DateTime finalIn) &&
                DateTime.TryParse($"{workDate:yyyy-MM-dd} {MergePreviewOutTime}", out DateTime finalOut) &&
                finalOut >= finalIn)
            {
                bool ok = await PersonnelSvc.MergeSelectedAttendancesAsync(
                    selectedLogIds: SelectedMergeLogIds.ToList(),
                    finalInTime: finalIn,
                    finalOutTime: finalOut,
                    adminId: AdminState.CurrentOnlineAdmin?.Id
                );

                if (ok)
                {
                    SelectedMergeLogIds.Clear();
                    EditingSubLogId = null;
                    await LoadMonthlySheetAsync();
                }
            }
        }

        // تبدیل رشته ساعت HH:mm به مجموع دقایق
        private int ParseHoursTextToMinutes(string timeText)
        {
            if (string.IsNullOrWhiteSpace(timeText)) return 0;
            var parts = timeText.Trim().Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out int h) && int.TryParse(parts[1], out int m))
                return Math.Max(0, (h * 60) + m);
            if (int.TryParse(timeText.Trim(), out int onlyHours))
                return Math.Max(0, onlyHours * 60);
            return 0;
        }
        // بازگرداندن یک روز اصلاح‌شده به حالت محاسبه خودکار سیستم همراه با بررسی مجوز ادمین
        protected async Task ResetManualOverrideAsync(DateTime date)
        {
            if (!canEditPerm || SelectedEmployeeId <= 0) return;
            await PersonnelSvc.ResetManualDailyOverrideAsync(SelectedEmployeeId, date, AdminState.CurrentOnlineAdmin?.Id);
            await LoadMonthlySheetAsync();
        }


        // اجرای فرمان چاپ مستقیم مرورگر برای ماهنامه
        protected async Task PrintTimesheetAsync()
        {
            try { await JSRuntime.InvokeVoidAsync("window.print"); } catch { }
        }

        // تولید و دانلود فایل اکسل (CSV UTF-8 با BOM) شامل تمام روزها و جمع‌های نهایی ماهنامه
        protected async Task ExportToExcelCsvAsync()
        {
            if (CurrentSheet == null || SelectedEmployeeId <= 0) return;

            var emp = Employees.FirstOrDefault(e => e.Id == SelectedEmployeeId);
            string empName = emp?.FullName ?? "Employee";
            string empCode = emp?.PersonnelCode ?? "-";

            var sb = new StringBuilder();
            sb.AppendLine($"\"Employee\",\"{empName}\",\"Code\",\"{empCode}\",\"Period\",\"{SelectedYear}/{SelectedMonth}\"");
            sb.AppendLine("\"Date\",\"Day\",\"Status\",\"Logs Count\",\"Late Penalty\",\"Regular Hours\",\"Overtime Hours\",\"Total Hours\",\"Note\"");

            foreach (var d in CurrentSheet.Days)
            {
                string statusText = d.Status.ToString();
                string noteClean = (d.AdminNote ?? string.Empty).Replace("\"", "'");
                sb.AppendLine($"\"{d.FormattedDate}\",\"{d.DayName}\",\"{statusText}\",\"{d.DayAttendances.Count}\",\"{d.LatePenaltyFormatted}\",\"{d.RegularFormatted}\",\"{d.OvertimeFormatted}\",\"{d.TotalFormatted}\",\"{noteClean}\"");
            }

            sb.AppendLine($"\"TOTAL\",\"\",\"Worked: {CurrentSheet.WorkedDaysCount}/{CurrentSheet.ExpectedWorkingDaysCount}\",\"\",\"{CurrentSheet.TotalLatePenaltyHours}\",\"{CurrentSheet.TotalRegularHours}\",\"{CurrentSheet.TotalOvertimeHours}\",\"{CurrentSheet.TotalCombinedHours}\",\"\"");

            string csvContent = sb.ToString();
            string fileName = $"Timesheet_{empCode}_{SelectedYear}_{SelectedMonth}.csv";

            string jsDownload = $@"
                var blob = new Blob(['\uFEFF' + {System.Text.Json.JsonSerializer.Serialize(csvContent)}], {{ type: 'text/csv;charset=utf-8;' }});
                var link = document.createElement('a');
                link.href = URL.createObjectURL(blob);
                link.download = '{fileName}';
                document.body.appendChild(link);
                link.click();
                document.body.removeChild(link);
            ";

            try { await JSRuntime.InvokeVoidAsync("eval", jsDownload); } catch { }
        }
        // استخراج سال‌های مجاز از تاریخ شروع به کار کارمند انتخاب‌شده تا سال جاری
        protected List<string> GetAllowedYearsForSelectedEmployee()
        {
            var allYears = CalendarManager.GetFormYears();
            var emp = Employees.FirstOrDefault(e => e.Id == SelectedEmployeeId);
            if (emp == null || emp.HireDate.Year <= 1900) return allYears;

            var hireParts = CalendarManager.GetDynamicFormattedDate(emp.HireDate).Split('/');
            var todayParts = CalendarManager.GetDynamicFormattedDate(DateTime.Today).Split('/');

            int minYear = (hireParts.Length >= 1 && int.TryParse(hireParts[0], out int hY)) ? hY : 0;
            int maxYear = (todayParts.Length >= 1 && int.TryParse(todayParts[0], out int tY)) ? tY : 9999;

            var filtered = allYears
                .Where(y => int.TryParse(y, out int yVal) && yVal >= minYear && yVal <= maxYear)
                .ToList();

            return filtered.Any() ? filtered : allYears;
        }

        // استخراج ماه‌های مجاز در سال انتخاب‌شده (از ماه شروع به کار تا ماه جاری)
        protected List<KeyValuePair<string, string>> GetAllowedMonthsForSelectedEmployee()
        {
            var allMonths = CalendarManager.GetFormMonths();
            var emp = Employees.FirstOrDefault(e => e.Id == SelectedEmployeeId);
            if (emp == null || emp.HireDate.Year <= 1900) return allMonths;

            var hireParts = CalendarManager.GetDynamicFormattedDate(emp.HireDate).Split('/');
            var todayParts = CalendarManager.GetDynamicFormattedDate(DateTime.Today).Split('/');

            int minMonth = (hireParts.Length >= 2 && hireParts[0] == SelectedYear && int.TryParse(hireParts[1], out int hM)) ? hM : 1;
            int maxMonth = (todayParts.Length >= 2 && todayParts[0] == SelectedYear && int.TryParse(todayParts[1], out int tM)) ? tM : 12;

            var filtered = allMonths
                .Where(m => int.TryParse(m.Key, out int mVal) && mVal >= minMonth && mVal <= maxMonth)
                .ToList();

            return filtered.Any() ? filtered : allMonths;
        }

        // همگام‌سازی خودکار سال و ماه انتخاب‌شده در صورت خارج بودن از بازه شروع به کار کارمند
        protected void ClampSelectedPeriodToEmployeeHireDate()
        {
            var allowedYears = GetAllowedYearsForSelectedEmployee();
            if (allowedYears.Any() && !allowedYears.Contains(SelectedYear))
            {
                SelectedYear = allowedYears.Last();
            }

            var allowedMonths = GetAllowedMonthsForSelectedEmployee();
            if (allowedMonths.Any() && !allowedMonths.Any(m => m.Key == SelectedMonth))
            {
                SelectedMonth = allowedMonths.Last().Key;
            }
        }

        // باز کردن پنجره ثبت دستی ساعت نهایی یا تعیین نوع مرخصی/غیبت برای یک روز
        protected void OpenManualOverrideModal(PersonnelService.MonthlyDaySheetItem dayItem)
        {
            if (!canEditPerm) return;
            TargetOverrideDay = dayItem;
            SelectedDayStatusType = string.IsNullOrWhiteSpace(dayItem.DayStatusType) ? "Normal" : dayItem.DayStatusType;
            ManualRegInput = dayItem.RegularFormatted;
            ManualOverInput = dayItem.OvertimeFormatted;
            ManualNoteInput = dayItem.AdminNote ?? string.Empty;
            ShowOverrideModal = true;
        }

        // ذخیره نهایی ساعت دستی یا نوع مرخصی/غیبت روز در دیتابیس و بازمحاسبه ماهنامه
        protected async Task SaveManualOverrideAsync()
        {
            if (TargetOverrideDay == null || SelectedEmployeeId <= 0) return;

            int regMins = SelectedDayStatusType == "Normal" ? ParseHoursTextToMinutes(ManualRegInput) : 0;
            int overMins = SelectedDayStatusType == "Normal" ? ParseHoursTextToMinutes(ManualOverInput) : 0;

            await PersonnelSvc.SaveManualDailyOverrideAsync(
                employeeId: SelectedEmployeeId,
                workDate: TargetOverrideDay.Date,
                finalRegularMinutes: regMins,
                finalOvertimeMinutes: overMins,
                dayStatusType: SelectedDayStatusType,
                adminNote: ManualNoteInput,
                adminId: AdminState.CurrentOnlineAdmin?.Id
            );

            ShowOverrideModal = false;
            await LoadMonthlySheetAsync();
        }     
        // شروع ویرایش سریع ساعت ورود و خروج یک تردد در زیرمنوی بازشونده روز
        protected void StartEditSubLog(Attendance log)
        {
            if (!canEditPerm) return;
            EditingSubLogId = log.Id;
            EditSubLogIn = log.ClockInTime?.ToString("HH:mm") ?? "07:00";
            EditSubLogOut = log.ClockOutTime?.ToString("HH:mm") ?? "17:30";
        }

        // ذخیره ویرایش سریع ساعت یک تردد در زیرمنوی روز
        protected async Task SaveEditSubLogAsync(Attendance log)
        {
            if (!canEditPerm || !log.ClockInTime.HasValue) return;
            if (DateTime.TryParse($"{log.ClockInTime.Value:yyyy-MM-dd} {EditSubLogIn}", out DateTime newIn) &&
                DateTime.TryParse($"{log.ClockInTime.Value:yyyy-MM-dd} {EditSubLogOut}", out DateTime newOut) &&
                newOut >= newIn)
            {
                await PersonnelSvc.SaveOrUpdateManualAttendanceAsync(
                    editingAttendanceId: log.Id,
                    employeeId: log.EmployeeId,
                    inTime: newIn,
                    outTime: newOut,
                    adminId: AdminState.CurrentOnlineAdmin?.Id,
                    auditReason: CalendarManager.Translate("PCal_AdminPanel_AuditEditReason")
                );
                EditingSubLogId = null;
                await LoadMonthlySheetAsync();
            }
        }
        // متغیرهای کنترل پنجره مودال ثبت یا ویرایش تک‌سند قطعی ماهانه و تسویه حقوق
        protected bool ShowArchivePayrollModal { get; set; } = false;
        protected PersonnelService.EmployeeMonthFinancialOverview? CurrentMonthFinOverview { get; set; }
        protected decimal FormApprovedSalary { get; set; } = 0m;
        protected decimal FormNewAdvanceTaken { get; set; } = 0m;
        protected decimal FormDebtDeducted { get; set; } = 0m;
        protected string FormArchiveNote { get; set; } = string.Empty;

        // محاسبه مانده بدهی واقعی کارمند پیش از اعمال تراکنش‌های همین سند (جلوگیری از دوبار حساب شدن در حالت ویرایش)
        protected decimal BaseDebtBeforeThisArchive => Math.Max(0m,
            (CurrentMonthFinOverview?.CurrentTotalCompanyDebt ?? 0m)
            - (CurrentMonthFinOverview?.MonthAdvancesTaken ?? 0m)
            + (CurrentMonthFinOverview?.MonthDebtRepaid ?? 0m));

        // محاسبه خودکار خالص حقوق پرداختی و مانده بدهی منتقل‌شده به ماه بعد در فرم مودال
        protected decimal CalculatedNetSalaryPaid => Math.Max(0m, FormApprovedSalary - FormDebtDeducted);
        protected decimal CalculatedRemainingDebt => Math.Max(0m, (BaseDebtBeforeThisArchive + FormNewAdvanceTaken) - FormDebtDeducted);

        /// <summary>
        /// مجموعه متدهای باز کردن، محاسبه و ثبت یا ویرایش تک‌سند قطعی ماهانه و تسویه حقوق در دیتابیس
        protected async Task OpenArchivePayrollModalAsync()
        {
            // بررسی مجوز ویرایش و اعتبار کارمند و دوره انتخاب‌شده
            if (!canEditPerm || SelectedEmployeeId <= 0 || CurrentSheet == null) return;

            int y = int.Parse(SelectedYear);
            int m = int.Parse(SelectedMonth);

            // واکشی سند قبلی (در صورت وجود) و مانده حساب مالی کارمند از سرویس پرسنل
            CurrentMonthFinOverview = await PersonnelSvc.GetEmployeeMonthFinancialOverviewAsync(
                employeeId: SelectedEmployeeId,
                targetYear: y,
                targetMonth: m,
                calendarType: CalendarManager.CalendarType
            );

            // بارگذاری مقادیر قبلی در صورت وجود سند ثبت‌شده برای همین ماه (جهت ویرایش همان تک‌سند)
            if (CurrentMonthFinOverview.ExistingArchive != null)
            {
                FormNewAdvanceTaken = CurrentMonthFinOverview.MonthAdvancesTaken;
                FormDebtDeducted = CurrentMonthFinOverview.MonthDebtRepaid;
                FormApprovedSalary = CurrentMonthFinOverview.MonthSalaryPaid + CurrentMonthFinOverview.MonthDebtRepaid;
                FormArchiveNote = CurrentMonthFinOverview.ExistingArchive.ArchiveNote ?? string.Empty;
            }
            else
            {
                FormApprovedSalary = 0m;
                FormNewAdvanceTaken = 0m;
                FormDebtDeducted = 0m;
                FormArchiveNote = string.Empty;
            }

            ShowArchivePayrollModal = true;
        }

        protected async Task SaveMonthlyArchiveAndPayrollAsync()
        {
            if (!canEditPerm || SelectedEmployeeId <= 0 || CurrentSheet == null) return;

            int y = int.Parse(SelectedYear);
            int m = int.Parse(SelectedMonth);

            // ذخیره یا به‌روزرسانی تک‌سند قطعی ماه و تراکنش‌های حقوق و مساعده در دیتابیس
            bool saved = await PersonnelSvc.SaveOrUpdateMonthlyArchiveAndPayrollAsync(
                employeeId: SelectedEmployeeId,
                targetYear: y,
                targetMonth: m,
                calendarType: CalendarManager.CalendarType,
                currentSheet: CurrentSheet,
                approvedMonthSalary: FormApprovedSalary,
                newAdvanceTaken: FormNewAdvanceTaken,
                debtDeductedThisMonth: FormDebtDeducted,
                note: FormArchiveNote,
                adminId: AdminState.CurrentOnlineAdmin?.Id
            );

            if (saved)
            {
                ShowArchivePayrollModal = false;
                await LoadMonthlySheetAsync();
            }
        }
        /// مجموعه متدهای باز کردن، محاسبه و ثبت یا ویرایش تک‌سند قطعی ماهانه و تسویه حقوق در دیتابیس
        /// </summary>

    }
}
