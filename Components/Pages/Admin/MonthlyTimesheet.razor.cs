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
    // صفحه مستقل ماهنامه جامع، ثبت تردد دستی، کنترل سریع ورود/خروج، رنگ‌بندی درصدی و ثبت کامل اعلانات
    public partial class MonthlyTimesheet : AppBaseComponent, IDisposable
    {
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;
        [Inject] public GeoLocationService GeoService { get; set; } = default!;
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;
        [Inject] public IJSRuntime JSRuntime { get; set; } = default!;

        // دریافت شناسه کارمند هنگام ورود مستقیم از جدول پرسنل یا کارنامه
        [Parameter] public int? InitialEmployeeId { get; set; }

        // نوع وضعیت انتخاب‌شده در مودال ثبت دستی/مرخصی
        protected string SelectedDayStatusType { get; set; } = "Normal";

        // متغیرهای ویرایش سریع یک رکورد تردد خاص در زیرمنوی بازشونده روز
        protected int? EditingSubLogId { get; set; } = null;
        protected string EditSubLogIn { get; set; } = "07:00";
        protected string EditSubLogOut { get; set; } = "17:30";

        // متغیرهای افزودن دستی رکورد جدید شروع و پایان تردد در یک روز مشخص
        protected DateTime? AddingLogForDate { get; set; } = null;
        protected string NewSubLogIn { get; set; } = "07:00";
        protected string NewSubLogOut { get; set; } = "17:30";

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
        // مقداردهی اولیه صفحه ماهنامه، احراز هویت ادمین و بارگذاری پرسنل محدوده شعبه مدیر
        protected override async Task OnInitializedAsync()
        {
            AdminState.OnChange += HandleStateChanged;
            await AdminState.CheckAccessAndRedirectAsync();

            if (AdminState.IsAuthorized)
            {
                await AdminState.LoadWorkSettingsAsync();
                Employees = await PersonnelSvc.GetEmployeesAsync(
                    onlyVisibleInKiosk: false,
                    restrictedMainCategoryId: AdminState.CurrentAdminBranchId
                );

                if (InitialEmployeeId.HasValue && Employees.Any(e => e.Id == InitialEmployeeId.Value))
                {
                    SelectedEmployeeId = InitialEmployeeId.Value;
                }
                else if (Employees.Any())
                {
                    SelectedEmployeeId = Employees.First().Id;
                }

                // تنظیم تقویم رسمی ماهنامه بر اساس دسته اصلی (شعبه) کارمند انتخاب‌شده
                SyncCalendarWithSelectedEmployee();
            }
        }
        // همگام‌سازی خودکار نوع تقویم ماهنامه با تقویم رسمی دسته اصلی کارمند انتخاب‌شده
        protected void SyncCalendarWithSelectedEmployee()
        {
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            var emp = Employees.FirstOrDefault(e => e.Id == SelectedEmployeeId);
            if (emp != null)
            {
                string prevCal = CalendarManager.CalendarType;
                CalendarManager.CalendarType = PersonnelSvc.GetEmployeeOfficialCalendarType(emp);

                // تنظیم سال و ماه جاری در تقویم جدید در صورت تفاوت تقویم کارمند با حالت قبلی
                if (prevCal != CalendarManager.CalendarType || string.IsNullOrEmpty(SelectedYear) || string.IsNullOrEmpty(SelectedMonth))
                {
                    CalendarManager.SyncFormCalendarFields(DateTime.Today, DateTime.Today);
                    SelectedYear = CalendarManager.ManualInYear ?? string.Empty;
                    SelectedMonth = CalendarManager.ManualInMonth ?? string.Empty;
                    ClampSelectedPeriodToEmployeeHireDate();
                }
            }
        }
        // محاسبه استایل گرادیان درصدی ردیف بر اساس سهم ساعت موظفی، اضافه‌کاری و غیبت/کسری
        protected string GetRowPercentageGradientStyle(PersonnelService.MonthlyDaySheetItem d)
        {
            // برای مرخصی‌ها و اصلاحات دستی خاص، رنگ ثابت همان وضعیت حفظ می‌شود
            if (d.Status == PersonnelService.DailySheetStatus.PaidLeave ||
                d.Status == PersonnelService.DailySheetStatus.SickLeave ||
                d.Status == PersonnelService.DailySheetStatus.UnpaidLeave ||
                d.Status == PersonnelService.DailySheetStatus.ManualOverride)
            {
                return string.Empty;
            }

            // استخراج سقف دقایق موظفی یک روز کاری از تنظیمات سرور
            var settings = AdminState.CurrentSettings;
            TimeSpan regStart = TimeSpan.TryParse(settings?.RegularStartTime ?? "07:00", out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(settings?.RegularEndTime ?? "17:30", out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            double expectedDayMins = Math.Max(1, (regEnd - regStart).TotalMinutes);

            bool isRtl = CurrentLanguage == "fa" || CurrentLanguage == "ar";
            string dir = isRtl ? "270deg" : "90deg";

            // رنگ‌های استاندارد وضعیت‌ها
            const string colorRegular = "#d1f2eb";   // سبز ملایم (موظفی)
            const string colorOvertime = "#ffe69c";  // طلایی (اضافه‌کاری)
            const string colorAbsent = "#ffd6d6";    // قرمز ملایم (غیبت/کسری)
            const string colorHoliday = "#fff8d6";   // زرد ملایم (تعطیل)

            // حالت روز تعطیل: نمایش سهم اضافه‌کاری در برابر زمینه تعطیل
            if (d.IsHoliday)
            {
                if (d.OvertimeMinutes <= 0) return string.Empty;
                double overPct = Math.Min(100, Math.Round((d.OvertimeMinutes / expectedDayMins) * 100, 1));
                return $"background: linear-gradient({dir}, {colorOvertime} 0%, {colorOvertime} {overPct}%, {colorHoliday} {overPct}%, {colorHoliday} 100%) !important;";
            }

            // محاسبه درصد سهم موظفی، اضافه‌کاری و کسری/غیبت در روزهای عادی
            double totalScale = Math.Max(expectedDayMins, d.RegularMinutes + d.OvertimeMinutes);
            double regPct = Math.Clamp(Math.Round((d.RegularMinutes / totalScale) * 100, 1), 0, 100);
            double overPctNormal = Math.Clamp(Math.Round((d.OvertimeMinutes / totalScale) * 100, 1), 0, 100 - regPct);
            double endOfWorkPct = Math.Clamp(regPct + overPctNormal, 0, 100);

            return $"background: linear-gradient({dir}, {colorRegular} 0%, {colorRegular} {regPct}%, {colorOvertime} {regPct}%, {colorOvertime} {endOfWorkPct}%, {colorAbsent} {endOfWorkPct}%, {colorAbsent} 100%) !important;";
        }

        // ذخیره سال و ماه انتخاب‌شده توسط ادمین در حافظه مرورگر
        protected async Task SaveSelectedPeriodToStorageAsync()
        {
            try
            {
                await LocalStorage.SetAsync("MonthlyTimesheet_LastYear", SelectedYear);
                await LocalStorage.SetAsync("MonthlyTimesheet_LastMonth", SelectedMonth);
            }
            catch { }
        }

        // بازیابی آخرین سال و ماه انتخاب‌شده ادمین یا انتخاب خودکار آخرین ماه حضور کارمند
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

            ClampSelectedPeriodToEmployeeHireDate();
        }
        // همگام‌سازی زبان نمایشی کاربر، اعمال تقویم رسمی دسته اصلی کارمند و بارگذاری جدول ماهنامه
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                // بازیابی کد زبان ذخیره‌شده کاربر از حافظه رمزنگاری‌شده مرورگر
                await LoadStoredLanguageAndCalendarAsync();
                if (CalendarManager != null)
                {
                    CalendarManager.CurrentLanguage = CurrentLanguage;
                }

                // تنظیم تقویم رسمی صفحه بر اساس دسته اصلی (شعبه) کارمند انتخاب‌شده
                SyncCalendarWithSelectedEmployee();

                // بازیابی آخرین سال و ماه انتخاب‌شده مدیر یا تاریخ آخرین حضور کارمند
                await InitializePeriodForAdminAsync();

                // تضمین انطباق مجدد تقویم پس از مقداردهی دوره زمانی ماهنامه
                SyncCalendarWithSelectedEmployee();

                // واکشی و محاسبه کامل ردیف‌های ماهنامه از سرویس پرسنل
                await LoadMonthlySheetAsync();

                // بازرندر رابط کاربری جهت نمایش داده‌های بارگذاری‌شده
                await InvokeAsync(StateHasChanged);
            }
        }

        // واکنش لحظه‌ای به تغییر وضعیت نشست یا زبان نمایشی سیستم
        private async void HandleStateChanged()
        {
            string prevLang = CurrentLanguage;
            await LoadStoredLanguageAndCalendarAsync();
            if (CalendarManager != null)
            {
                CalendarManager.CurrentLanguage = CurrentLanguage;
            }
            if (prevLang != CurrentLanguage)
            {
                SyncCalendarWithSelectedEmployee();
                await LoadMonthlySheetAsync();
                await InvokeAsync(StateHasChanged);
            }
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

        // ثبت سریع ورود (AdminFast) در ماهنامه همراه با مختصات مکانی ادمین و ثبت در اعلانات
        protected async Task FastClockInFromMonthlyAsync()
        {
            if (!canEditPerm || SelectedEmployeeId <= 0) return;

            try
            {
                int? currentAdminId = AdminState.CurrentOnlineAdmin?.Id;
                string currentAdminName = AdminState.CurrentOnlineAdmin?.Username ?? "Admin";
                var now = DateTime.Now;
                var adminLoc = await GeoService.GetCurrentDeviceLocationAsync();

                var result = await PersonnelSvc.RecordClockInAsync(
                    employeeId: SelectedEmployeeId,
                    clockInTime: now,
                    entrySource: "AdminFast",
                    coordinates: adminLoc.FormattedCoordinates,
                    locationName: null,
                    adminId: currentAdminId
                );

                var targetEmp = Employees.FirstOrDefault(e => e.Id == SelectedEmployeeId);
                if (!result.Success)
                {
                    TriggerToast("Timesheet", "QuickAttendance", "PCal_MainHome_AlreadyHasOpenRecord", isError: true, targetEmp: targetEmp);
                    return;
                }

                string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{targetEmp?.FullName ?? "-"}»</span>";
                TriggerToast(
                    category: "Timesheet",
                    subCategory: "QuickAttendance",
                    messageKey: "PCal_AdminPanel_FastInSuccess",
                    args: new object[] { coloredEmpName },
                    isError: false,
                    targetEmp: targetEmp,
                    eventDate: now.ToString("yyyy-MM-dd"),
                    eventTime: now.ToString("HH:mm:ss")
                );

                if (adminLoc.Success && !string.IsNullOrEmpty(adminLoc.FormattedCoordinates))
                {
                    await GeoService.LogLocationAuditSilentlyAsync(
                        subCategory: "AdminLocation",
                        messageKey: "PCal_Loc_AdminFastInLocLog",
                        args: new object[] { coloredEmpName, adminLoc.FormattedCoordinates },
                        actorAdminId: currentAdminId,
                        actorAdminUsername: currentAdminName,
                        targetEmp: targetEmp,
                        eventDate: now.ToString("yyyy-MM-dd"),
                        eventTime: now.ToString("HH:mm:ss")
                    );
                }

                await LoadMonthlySheetAsync();
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("MonthlyTimesheet.FastClockInFromMonthlyAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // ثبت سریع خروج (AdminFast) روی تردد باز در ماهنامه همراه با مختصات مکانی و ثبت در اعلانات
        protected async Task FastClockOutFromMonthlyAsync(int attendanceId)
        {
            if (!canEditPerm || attendanceId <= 0) return;

            try
            {
                int? currentAdminId = AdminState.CurrentOnlineAdmin?.Id;
                string currentAdminName = AdminState.CurrentOnlineAdmin?.Username ?? "Admin";
                var now = DateTime.Now;
                var adminLoc = await GeoService.GetCurrentDeviceLocationAsync();

                var updated = await PersonnelSvc.RecordClockOutAsync(
                    attendanceId: attendanceId,
                    clockOutTime: now,
                    coordinates: adminLoc.FormattedCoordinates,
                    adminId: currentAdminId
                );

                if (updated != null)
                {
                    var targetEmp = Employees.FirstOrDefault(e => e.Id == updated.EmployeeId);
                    string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{targetEmp?.FullName ?? "-"}»</span>";

                    TriggerToast(
                        category: "Timesheet",
                        subCategory: "QuickAttendance",
                        messageKey: "PCal_AdminPanel_FastOutSuccess",
                        args: new object[] { coloredEmpName },
                        isError: false,
                        targetEmp: targetEmp,
                        eventDate: now.ToString("yyyy-MM-dd"),
                        eventTime: now.ToString("HH:mm:ss")
                    );

                    if (adminLoc.Success && !string.IsNullOrEmpty(adminLoc.FormattedCoordinates))
                    {
                        await GeoService.LogLocationAuditSilentlyAsync(
                            subCategory: "AdminLocation",
                            messageKey: "PCal_Loc_AdminFastOutLocLog",
                            args: new object[] { coloredEmpName, adminLoc.FormattedCoordinates },
                            actorAdminId: currentAdminId,
                            actorAdminUsername: currentAdminName,
                            targetEmp: targetEmp,
                            eventDate: now.ToString("yyyy-MM-dd"),
                            eventTime: now.ToString("HH:mm:ss")
                        );
                    }

                    await LoadMonthlySheetAsync();
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("MonthlyTimesheet.FastClockOutFromMonthlyAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // باز کردن فرم افزودن رکورد شروع و پایان دستی جدید برای یک روز مشخص در ماهنامه
        protected void StartAddManualSubLog(DateTime workDate)
        {
            if (!canEditPerm) return;
            AddingLogForDate = workDate.Date;
            ExpandedLogsDate = workDate.Date;
            EditingSubLogId = null;
            NewSubLogIn = AdminState.CurrentSettings?.RegularStartTime ?? "07:00";
            NewSubLogOut = AdminState.CurrentSettings?.RegularEndTime ?? "17:30";
        }

        // ذخیره رکورد شروع و پایان دستی جدید همراه با جلوگیری از تردد تکراری یا هم‌پوشان و ثبت در اعلانات
        protected async Task SaveNewManualSubLogAsync(DateTime workDate)
        {
            if (!canEditPerm || SelectedEmployeeId <= 0) return;

            var targetEmp = Employees.FirstOrDefault(e => e.Id == SelectedEmployeeId);

            if (!DateTime.TryParse($"{workDate:yyyy-MM-dd} {NewSubLogIn}", out DateTime newIn) ||
                !DateTime.TryParse($"{workDate:yyyy-MM-dd} {NewSubLogOut}", out DateTime newOut))
            {
                TriggerToast("Timesheet", "Validation", "PCal_Archive_InvalidTimeFormatErr", isError: true, targetEmp: targetEmp);
                return;
            }

            var res = await PersonnelSvc.SaveOrUpdateManualAttendanceWithValidationAsync(
                editingAttendanceId: null,
                employeeId: SelectedEmployeeId,
                inTime: newIn,
                outTime: newOut,
                adminId: AdminState.CurrentOnlineAdmin?.Id,
                auditReason: CalendarManager.Translate("PCal_AdminPanel_AuditEditReason"),
                calManager: CalendarManager
            );

            if (!res.Success)
            {
                toastCategory = "Timesheet";
                toastSubCategory = "Validation";
                toastMessageKey = string.Empty;
                toastMessageArgs = null;
                toastMessage = res.ErrorMessage;
                isToastError = true;
                toastTargetEmployee = targetEmp;
                showToast = true;
                return;
            }



            AddingLogForDate = null;
            await LoadMonthlySheetAsync();
        }

        protected HashSet<int> SelectedMergeLogIds { get; set; } = new();
        protected string MergePreviewInTime { get; set; } = "07:00";
        protected string MergePreviewOutTime { get; set; } = "17:30";

        protected void ToggleDayLogs(DateTime date)
        {
            SelectedMergeLogIds.Clear();
            EditingSubLogId = null;
            AddingLogForDate = null;

            if (ExpandedLogsDate.HasValue && ExpandedLogsDate.Value.Date == date.Date)
                ExpandedLogsDate = null;
            else
                ExpandedLogsDate = date.Date;
        }

        protected void ToggleMergeLogSelection(Attendance log, List<Attendance> allDayLogs, object? isCheckedObj)
        {
            if (!canEditPerm) return;
            bool isChecked = isCheckedObj is bool b && b;

            if (isChecked)
                SelectedMergeLogIds.Add(log.Id);
            else
                SelectedMergeLogIds.Remove(log.Id);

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

        protected async Task ResetManualOverrideAsync(DateTime date)
        {
            if (!canEditPerm || SelectedEmployeeId <= 0) return;
            await PersonnelSvc.ResetManualDailyOverrideAsync(SelectedEmployeeId, date, AdminState.CurrentOnlineAdmin?.Id);
            await LoadMonthlySheetAsync();
        }

        // اجرای چاپ مستقیم ماهنامه همراه با ثبت رویداد در تاریخچه اعلانات
        protected async Task PrintTimesheetAsync()
        {
            try
            {
                await PersonnelSvc.LogTimesheetActivityAsync(
                    SelectedEmployeeId,
                    AdminState.CurrentOnlineAdmin?.Id,
                    "PrintTimesheet",
                    "PCal_Monthly_PrintBtn",
                    $"{SelectedYear}/{SelectedMonth}",
                    "Info"
                );
                await JSRuntime.InvokeVoidAsync("window.print");
            }
            catch { }
        }

        // تولید فایل اکسل ماهنامه همراه با ثبت رویداد در تاریخچه اعلانات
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

            try
            {
                await PersonnelSvc.LogTimesheetActivityAsync(
                    SelectedEmployeeId,
                    AdminState.CurrentOnlineAdmin?.Id,
                    "ExportExcelTimesheet",
                    "PCal_Monthly_ExportExcelBtn",
                    $"{SelectedYear}/{SelectedMonth}",
                    "Info"
                );
                await JSRuntime.InvokeVoidAsync("eval", jsDownload);
            }
            catch { }
        }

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

        protected void StartEditSubLog(Attendance log)
        {
            if (!canEditPerm) return;
            EditingSubLogId = log.Id;
            AddingLogForDate = null;
            EditSubLogIn = log.ClockInTime?.ToString("HH:mm") ?? "07:00";
            EditSubLogOut = log.ClockOutTime?.ToString("HH:mm") ?? "17:30";
        }

        // ذخیره ویرایش سریع ساعت یک تردد در زیرمنوی روز همراه با کنترل تکراری/هم‌پوشان بودن و ثبت در اعلانات
        protected async Task SaveEditSubLogAsync(Attendance log)
        {
            if (!canEditPerm || !log.ClockInTime.HasValue) return;

            var targetEmp = Employees.FirstOrDefault(e => e.Id == log.EmployeeId);

            if (!DateTime.TryParse($"{log.ClockInTime.Value:yyyy-MM-dd} {EditSubLogIn}", out DateTime newIn) ||
                !DateTime.TryParse($"{log.ClockInTime.Value:yyyy-MM-dd} {EditSubLogOut}", out DateTime newOut))
            {
                TriggerToast("Timesheet", "Validation", "PCal_Archive_InvalidTimeFormatErr", isError: true, targetEmp: targetEmp);
                return;
            }

            var res = await PersonnelSvc.SaveOrUpdateManualAttendanceWithValidationAsync(
                editingAttendanceId: log.Id,
                employeeId: log.EmployeeId,
                inTime: newIn,
                outTime: newOut,
                adminId: AdminState.CurrentOnlineAdmin?.Id,
                auditReason: CalendarManager.Translate("PCal_AdminPanel_AuditEditReason"),
                calManager: CalendarManager
            );

            if (!res.Success)
            {
                toastCategory = "Timesheet";
                toastSubCategory = "Validation";
                toastMessageKey = string.Empty;
                toastMessageArgs = null;
                toastMessage = res.ErrorMessage;
                isToastError = true;
                toastTargetEmployee = targetEmp;
                showToast = true;
                return;
            }

            EditingSubLogId = null;
            await LoadMonthlySheetAsync();
        }
    }
}
