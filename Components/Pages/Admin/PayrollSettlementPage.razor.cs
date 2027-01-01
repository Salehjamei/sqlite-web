using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace sqlite_web.Components.Pages.Admin
{
    // صفحه مستقل تمام‌صفحه مدیریت سند قطعی کارکرد ماهانه، کنترل تداخل ترددها و تایید/رد دستی اضافه‌کاری
    public partial class PayrollSettlementPage : AppBaseComponent, IDisposable
    {
        // اتصال به رویداد تغییر زبان و تقویم از ویجت شناور جهت بازرندر آنی صفحه بدون نیاز به رفرش
        protected override void OnInitialized()
        {
            AdminState.OnChange += HandleStateChanged;
        }

        private async void HandleStateChanged()
        {
            string prevLang = CurrentLanguage;
            await LoadStoredLanguageAndCalendarAsync();
            if (CalendarManager == null) CalendarManager = new PCalendar();
            CalendarManager.CurrentLanguage = CurrentLanguage;
            if (prevLang != CurrentLanguage)
            {
                await InvokeAsync(StateHasChanged);
            }
        }


        public void Dispose()
        {
            AdminState.OnChange -= HandleStateChanged;
        }

        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public EmployeeFinancialService FinancialSvc { get; set; } = default!;
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;
        [Inject] public NavigationManager NavManager { get; set; } = default!;
        [Inject] public IJSRuntime JSRuntime { get; set; } = default!;

        [Parameter] public int EmployeeId { get; set; }
        [Parameter] public int TargetYear { get; set; }
        [Parameter] public int TargetMonth { get; set; }

        protected Employee? TargetEmployee { get; set; }
        protected PersonnelService.EmployeeMonthlySheetResult? CurrentSheet { get; set; }
        protected EmployeeFinancialService.EmployeeMonthArchiveOverview? Overview { get; set; }
        protected string FormArchiveNote { get; set; } = string.Empty;
        protected string StatusBannerMessage { get; set; } = string.Empty;
        protected string StatusBannerCss { get; set; } = "alert-success";

        protected List<EmployeeFinancialService.ArchivedDaySnapshot> ArchivedDaysList { get; set; } = new();
        protected string? ExpandedArchivedDate { get; set; }

        protected EmployeeFinancialService.ArchivedDaySnapshot? EditingArchiveDay { get; set; }
        protected string ArchDayStatusType { get; set; } = "Normal";
        protected string ArchDayRegInput { get; set; } = "00:00";
        protected string ArchDayOverInput { get; set; } = "00:00";
        protected string ArchDayNoteInput { get; set; } = string.Empty;

        protected string? AddingLogForArchiveDate { get; set; }
        protected string NewArchLogIn { get; set; } = "07:00";
        protected string NewArchLogOut { get; set; } = "17:30";

        protected int? EditingArchLogIndex { get; set; }
        protected string EditArchLogIn { get; set; } = "07:00";
        protected string EditArchLogOut { get; set; } = "17:30";

        // بررسی سطح دسترسی ادمین و بارگذاری اولیه تنظیمات زبان و تقویم از کلاس پایه
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                await AdminState.CheckAccessAndRedirectAsync();
                await LoadStoredLanguageAndCalendarAsync();
                if (CalendarManager == null) CalendarManager = new PCalendar();
                CalendarManager.CurrentLanguage = CurrentLanguage;

                await LoadAllPageDataAsync();
                await InvokeAsync(StateHasChanged);
            }
        }

        // واکشی اطلاعات کارمند، قوانین ساعت کاری، ماهنامه زنده و سند قطعی از دیتابیس
        private async Task LoadAllPageDataAsync()
        {
            if (EmployeeId <= 0) return;

            await AdminState.LoadWorkSettingsAsync();
            TargetEmployee = await PersonnelSvc.GetEmployeeByIdAsync(EmployeeId);
            if (TargetEmployee == null) return;

            CurrentSheet = await PersonnelSvc.GetEmployeeMonthlySheetAsync(
                employeeId: EmployeeId,
                targetYear: TargetYear,
                targetMonth: TargetMonth,
                calManager: CalendarManager,
                settings: AdminState.CurrentSettings
            );

            await ReloadArchiveOverviewAsync();
        }

        // بارگذاری مجدد سند قطعی ماهانه و بازگشایی ردیف‌های اسنپ‌شات از JSON
        private async Task ReloadArchiveOverviewAsync()
        {
            Overview = await FinancialSvc.GetEmployeeMonthArchiveOverviewAsync(
                employeeId: EmployeeId,
                targetYear: TargetYear,
                targetMonth: TargetMonth,
                calendarType: CalendarManager.CalendarType
            );

            ArchivedDaysList = new();
            if (Overview.ExistingArchive != null)
            {
                FormArchiveNote = Overview.ExistingArchive.ArchiveNote ?? string.Empty;

                if (!string.IsNullOrWhiteSpace(Overview.ExistingArchive.FrozenDailySnapshotJson))
                {
                    try
                    {
                        ArchivedDaysList = JsonSerializer.Deserialize<List<EmployeeFinancialService.ArchivedDaySnapshot>>(
                            Overview.ExistingArchive.FrozenDailySnapshotJson) ?? new();

                        // همگام‌سازی مقادیر خام اضافه‌کاری برای اسنپ‌شات‌های قدیمی
                        foreach (var item in ArchivedDaysList)
                        {
                            if (item.RawOvertimeMinutes == 0 && item.OvertimeMinutes > 0)
                            {
                                item.RawOvertimeMinutes = item.OvertimeMinutes;
                                item.RawOvertimeFormatted = item.OvertimeFormatted;
                            }
                        }
                    }
                    catch { }
                }
            }
        }
        // ثبت نهایی و قفل کردن جدول کارکرد ماهانه در دیتابیس
        protected async Task SaveSettlementAsync()
        {
            if (EmployeeId <= 0 || CurrentSheet == null) return;

            bool ok = await FinancialSvc.SaveOrUpdateMonthlyArchiveOnlyAsync(
                employeeId: EmployeeId,
                targetYear: TargetYear,
                targetMonth: TargetMonth,
                calendarType: CalendarManager.CalendarType,
                currentSheet: CurrentSheet,
                note: FormArchiveNote,
                adminId: AdminState.CurrentOnlineAdmin?.Id
            );

            if (ok)
            {
                await ReloadArchiveOverviewAsync();
                ShowAlert("alert-success", "سند قطعی کارکرد ماهانه با موفقیت صادر و قفل شد.");
            }
            else
            {
                ShowAlert("alert-danger", "خطا در صدور سند قطعی؛ لطفاً سطح دسترسی خود را بررسی کنید.");
            }
        }

        // تایید دستی اضافه‌کاری انجام‌شده برای یک روز مشخص توسط ادمین
        protected async Task ApproveDayOvertimeAsync(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            if (Overview?.ExistingArchive == null) return;

            int approvedMins = day.RawOvertimeMinutes > 0 ? day.RawOvertimeMinutes : day.OvertimeMinutes;
            day.OvertimeMinutes = approvedMins;
            day.OvertimeFormatted = $"{approvedMins / 60:00}:{approvedMins % 60:00}";
            day.TotalFormatted = $"{(day.RegularMinutes + approvedMins) / 60:00}:{(day.RegularMinutes + approvedMins) % 60:00}";
            day.OvertimeApprovalStatus = "Approved";

            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();
            ShowAlert("alert-success", $"اضافه‌کاری روز {day.DayName} ({day.FormattedDate}) به میزان {day.OvertimeFormatted} تایید شد.");
        }

        // رد دستی اضافه‌کاری انجام‌شده برای یک روز مشخص و صفر کردن دقایق اضافه‌کاری آن روز
        protected async Task RejectDayOvertimeAsync(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            if (Overview?.ExistingArchive == null) return;

            if (day.RawOvertimeMinutes == 0 && day.OvertimeMinutes > 0)
            {
                day.RawOvertimeMinutes = day.OvertimeMinutes;
                day.RawOvertimeFormatted = day.OvertimeFormatted;
            }

            day.OvertimeMinutes = 0;
            day.OvertimeFormatted = "00:00";
            day.TotalFormatted = $"{day.RegularMinutes / 60:00}:{day.RegularMinutes % 60:00}";
            day.OvertimeApprovalStatus = "Rejected";

            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();
            ShowAlert("alert-warning", $"اضافه‌کاری روز {day.DayName} ({day.FormattedDate}) رد شد و از جمع کل ماه کسر گردید.");
        }       
        // افزودن تردد دستی به روز قفل‌شده همراه با کنترل تکراری بودن یا هم‌پوشانی بازه زمانی
        protected async Task AddLogToArchiveDayAsync(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            if (Overview?.ExistingArchive == null) return;

            if (!ValidateTimeRangeWithDuplicateCheck(day, NewArchLogIn, NewArchLogOut, null, out string errorMsg))
            {
                ShowAlert("alert-danger", errorMsg);
                return;
            }

            day.Logs.Add(new EmployeeFinancialService.ArchivedAttendanceLogSnapshot
            {
                ClockInText = NewArchLogIn.Trim(),
                ClockOutText = NewArchLogOut.Trim(),
                EntrySource = "AdminManual"
            });

            AddingLogForArchiveDate = null;
            ExpandedArchivedDate = day.FormattedDate;
            RecalculateArchivedDayFromLogs(day);
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();
            ShowAlert("alert-success", string.Format(CalendarManager.Translate("PCal_Archive_LogAddedMsg"), NewArchLogIn, NewArchLogOut, day.FormattedDate));
        }

        // ذخیره ویرایش ساعت ورود و خروج تردد قفل‌شده همراه با کنترل تکراری بودن یا هم‌پوشانی بازه زمانی
        protected async Task SaveEditArchiveSubLogAsync(EmployeeFinancialService.ArchivedDaySnapshot day, int index)
        {
            if (Overview?.ExistingArchive == null || index < 0 || index >= day.Logs.Count) return;

            if (!ValidateTimeRangeWithDuplicateCheck(day, EditArchLogIn, EditArchLogOut, index, out string errorMsg))
            {
                ShowAlert("alert-danger", errorMsg);
                return;
            }

            day.Logs[index].ClockInText = EditArchLogIn.Trim();
            day.Logs[index].ClockOutText = EditArchLogOut.Trim();
            EditingArchLogIndex = null;

            RecalculateArchivedDayFromLogs(day);
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();
            ShowAlert("alert-success", CalendarManager.Translate("PCal_Archive_LogEditedMsg"));
        }

        // بررسی معتبر بودن فرمت ساعت و عدم تکراری بودن یا هم‌پوشانی با سایر ترددهای همان روز
        private bool ValidateTimeRangeWithDuplicateCheck(
            EmployeeFinancialService.ArchivedDaySnapshot day,
            string inStr,
            string outStr,
            int? ignoreIndex,
            out string errorMessage)
        {
            errorMessage = string.Empty;

            if (!TryParseExactMinutes(inStr, out int newStart) || !TryParseExactMinutes(outStr, out int newEnd))
            {
                errorMessage = CalendarManager.Translate("PCal_Archive_InvalidTimeFormatErr");
                return false;
            }

            if (newEnd <= newStart)
            {
                errorMessage = CalendarManager.Translate("PCal_Archive_EndBeforeStartErr");
                return false;
            }

            // پیمایش تمام ترددهای ثبت‌شده در همین روز جهت تشخیص تایم تکراری یا هم‌پوشانی
            for (int i = 0; i < day.Logs.Count; i++)
            {
                if (ignoreIndex.HasValue && ignoreIndex.Value == i) continue;

                var existing = day.Logs[i];
                if (TryParseExactMinutes(existing.ClockInText, out int exStart) &&
                    TryParseExactMinutes(existing.ClockOutText, out int exEnd))
                {
                    if (newStart == exStart && newEnd == exEnd)
                    {
                        errorMessage = string.Format(CalendarManager.Translate("PCal_Archive_DuplicateTimeErr"), existing.ClockInText, existing.ClockOutText);
                        return false;
                    }

                    if (newStart < exEnd && newEnd > exStart)
                    {
                        errorMessage = string.Format(CalendarManager.Translate("PCal_Archive_OverlapTimeErr"), inStr, outStr, existing.ClockInText, existing.ClockOutText);
                        return false;
                    }
                }
            }

            return true;
        }

        // شروع ویرایش دستی اطلاعات یک روز درون جدول سند قطعی
        protected void StartEditArchiveDay(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            EditingArchiveDay = day;
            ArchDayStatusType = string.IsNullOrWhiteSpace(day.DayStatusType) ? "Normal" : day.DayStatusType;
            ArchDayRegInput = day.RegularFormatted;
            ArchDayOverInput = day.OvertimeFormatted;
            ArchDayNoteInput = day.AdminNote ?? string.Empty;
        }

        // ذخیره تغییرات دستی اعمال‌شده روی یک روز درون جدول سند قطعی
        protected async Task SaveArchiveDayEditAsync()
        {
            if (EditingArchiveDay == null || Overview?.ExistingArchive == null) return;

            int regMins = ArchDayStatusType == "Normal" ? ParseHHMM(ArchDayRegInput) : 0;
            int overMins = ArchDayStatusType == "Normal" ? ParseHHMM(ArchDayOverInput) : 0;

            EditingArchiveDay.DayStatusType = ArchDayStatusType;
            EditingArchiveDay.StatusName = ArchDayStatusType == "Normal" ? "ManualOverride" : ArchDayStatusType;
            EditingArchiveDay.RegularMinutes = regMins;
            EditingArchiveDay.RawOvertimeMinutes = overMins;
            EditingArchiveDay.OvertimeMinutes = overMins;
            EditingArchiveDay.OvertimeApprovalStatus = overMins > 0 ? "Approved" : "None";
            EditingArchiveDay.RegularFormatted = $"{regMins / 60:00}:{regMins % 60:00}";
            EditingArchiveDay.RawOvertimeFormatted = $"{overMins / 60:00}:{overMins % 60:00}";
            EditingArchiveDay.OvertimeFormatted = $"{overMins / 60:00}:{overMins % 60:00}";
            EditingArchiveDay.TotalFormatted = $"{(regMins + overMins) / 60:00}:{(regMins + overMins) % 60:00}";
            EditingArchiveDay.AdminNote = ArchDayNoteInput;

            EditingArchiveDay.AdminNote = ArchDayNoteInput;
            EditingArchiveDay.RecordedByAdminInfo = $"{AdminState.CurrentOnlineAdmin?.Username ?? "Admin"} ({DateTime.Now:HH:mm})";
            EditingArchiveDay = null;

            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();
            ShowAlert("alert-success", CalendarManager.Translate("PCal_Archive_DayEditedMsg"));
        }

        // حذف یک تردد از ریز ترددهای روز قفل‌شده
        protected async Task DeleteArchiveSubLogAsync(EmployeeFinancialService.ArchivedDaySnapshot day, int index)
        {
            if (Overview?.ExistingArchive == null || index < 0 || index >= day.Logs.Count) return;
            day.Logs.RemoveAt(index);
            RecalculateArchivedDayFromLogs(day);
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();
            ShowAlert("alert-warning", CalendarManager.Translate("PCal_Archive_LogDeletedMsg"));
        }
        // بازگشت مستقیم به صفحه ماهنامه جامع همان کارمند
        protected void GoBack() => NavManager.NavigateTo($"/admin/monthly-report/{EmployeeId}");

        // باز و بسته کردن کشوی نمایش ریز ترددهای هر روز
        protected void ToggleArchivedDayLogs(string formattedDate)
        {
            ExpandedArchivedDate = (ExpandedArchivedDate == formattedDate) ? null : formattedDate;
        }

        // ترجمه وضعیت روز بر اساس زبان انتخابی سیستم
        protected string GetTranslatedArchiveStatus(string statusName) => statusName switch
        {
            "Complete" => CalendarManager.Translate("PCal_Monthly_StatusComplete"),
            "Incomplete" => CalendarManager.Translate("PCal_Monthly_StatusIncomplete"),
            "Absent" => CalendarManager.Translate("PCal_Monthly_StatusAbsent"),
            "Holiday" => CalendarManager.Translate("PCal_Monthly_StatusHoliday"),
            "ManualOverride" => CalendarManager.Translate("PCal_MainHome_SourceManual"),
            "PaidLeave" => CalendarManager.Translate("PCal_Monthly_PaidLeave"),
            "SickLeave" => CalendarManager.Translate("PCal_Monthly_SickLeave"),
            "UnpaidLeave" => CalendarManager.Translate("PCal_Monthly_UnpaidLeave"),
            _ => statusName
        };

        // نمایش پیام بازخورد در بالای صفحه
        private void ShowAlert(string css, string msg)
        {
            StatusBannerCss = css;
            StatusBannerMessage = msg;
        }

        // تبدیل دقیق رشته ساعت به کل دقایق روز با اعتبارسنجی بازه مجاز
        private bool TryParseExactMinutes(string txt, out int totalMinutes)
        {
            totalMinutes = 0;
            var p = (txt ?? "").Trim().Split(':');
            if (p.Length == 2 &&
                int.TryParse(p[0], out int h) &&
                int.TryParse(p[1], out int m) &&
                h >= 0 && h <= 23 && m >= 0 && m <= 59)
            {
                totalMinutes = h * 60 + m;
                return true;
            }
            return false;
        }

        // تبدیل رشته ساعت و دقیقه به عدد صحیح کل دقایق
        private int ParseHHMM(string txt)
        {
            return TryParseExactMinutes(txt, out int mins) ? mins : 0;
        }
        // بازمحاسبه خودکار دقایق موظفی و اضافه‌کاری روز از روی ترددهای ثبت‌شده در سند قطعی
        private void RecalculateArchivedDayFromLogs(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            var settings = AdminState.CurrentSettings;
            TimeSpan regStart = TimeSpan.TryParse(settings?.RegularStartTime ?? "07:00", out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(settings?.RegularEndTime ?? "17:30", out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            bool isOvertimeEnabled = settings?.EnableOvertimeCalculation ?? true;

            double regMins = 0;
            double overMins = 0;

            foreach (var lg in day.Logs)
            {
                if (!TryParseExactMinutes(lg.ClockInText, out int cInMins) ||
                    !TryParseExactMinutes(lg.ClockOutText, out int cOutMins) ||
                    cOutMins <= cInMins)
                {
                    continue;
                }

                int sStartMins = (int)regStart.TotalMinutes;
                int sEndMins = (int)regEnd.TotalMinutes;

                if (day.IsHoliday)
                {
                    if (isOvertimeEnabled) overMins += (cOutMins - cInMins);
                    continue;
                }

                if (isOvertimeEnabled && cInMins < sStartMins)
                    overMins += Math.Min(cOutMins, sStartMins) - cInMins;

                int effIn = Math.Max(cInMins, sStartMins);
                int effOut = Math.Min(cOutMins, sEndMins);
                if (effIn < effOut)
                    regMins += (effOut - effIn);

                if (isOvertimeEnabled && cOutMins > sEndMins)
                    overMins += cOutMins - Math.Max(cInMins, sEndMins);
            }

            int finalReg = (int)Math.Round(regMins);
            int finalRawOver = isOvertimeEnabled ? (int)Math.Round(overMins) : 0;

            day.DayStatusType = "Normal";
            day.StatusName = day.Logs.Any() ? "Complete" : (day.IsHoliday ? "Holiday" : "Absent");
            day.RegularMinutes = finalReg;
            day.RawOvertimeMinutes = finalRawOver;
            day.OvertimeMinutes = finalRawOver > 0 ? finalRawOver : 0;
            day.OvertimeApprovalStatus = finalRawOver > 0 ? "Pending" : "None";
            day.RegularFormatted = $"{finalReg / 60:00}:{finalReg % 60:00}";
            day.RawOvertimeFormatted = $"{finalRawOver / 60:00}:{finalRawOver % 60:00}";
            day.OvertimeFormatted = $"{day.OvertimeMinutes / 60:00}:{day.OvertimeMinutes % 60:00}";
            day.TotalFormatted = $"{(finalReg + day.OvertimeMinutes) / 60:00}:{(finalReg + day.OvertimeMinutes) % 60:00}";
        }
        // تولید و دانلود فایل اکسل رسمی و رنگ‌بندی‌شده از سند قطعی قفل‌شده ماهانه
        protected async Task ExportSettlementExcelAsync()
        {
            // جلوگیری از اجرای عملیات در صورت بارگذاری نشدن کارمند یا خالی بودن جدول سند قطعی
            if (TargetEmployee == null || !ArchivedDaysList.Any()) return;

            // تعیین جهت چیدمان فایل اکسل و عنوان دوره زمانی بر اساس تقویم رسمی شعبه کارمند
            bool isRtl = CurrentLanguage == "fa" || CurrentLanguage == "ar";
            string periodText = CalendarManager.GetDynamicMonthText(TargetYear, TargetMonth);

            // محاسبه مجموع دقایق موظفی، اضافه‌کاری تاییدشده، کسورات و روزهای کاری سند قفل‌شده
            int totalRegMins = ArchivedDaysList.Sum(d => d.RegularMinutes);
            int totalOverMins = ArchivedDaysList.Sum(d => d.OvertimeMinutes);
            int totalDedMins = ArchivedDaysList.Sum(d => d.DeductionMinutes);
            int workedDays = ArchivedDaysList.Count(d => d.RegularMinutes > 0 || d.OvertimeMinutes > 0);
            int expectedDays = ArchivedDaysList.Count(d => !d.IsHoliday);

            // تبدیل ردیف‌های سند قطعی به ساختار جدول اکسل همراه با ترجمه وضعیت و رنگ متناظر هر روز
            var excelRows = ArchivedDaysList.Select(ad =>
            {
                string statusText = GetTranslatedArchiveStatus(ad.StatusName);
                string bgColor = ad.IsHoliday ? "#fff8d6"
                    : (ad.StatusName == "Complete" ? "#e6f7ed"
                    : (ad.StatusName == "Incomplete" ? "#fff2f2"
                    : (ad.StatusName == "ManualOverride" ? "#e6f0ff"
                    : (ad.StatusName == "PaidLeave" ? "#e0f7fa"
                    : (ad.StatusName == "SickLeave" ? "#f3e8ff"
                    : (ad.StatusName == "UnpaidLeave" ? "#f8d7da" : "#ffd6d6"))))));

                return (
                    Date: ad.FormattedDate,
                    Day: ad.DayName,
                    StatusText: statusText,
                    BgColor: bgColor,
                    LogsCount: ad.Logs.Count,
                    Penalty: ad.LatePenaltyFormatted,
                    Regular: ad.RegularFormatted,
                    Overtime: ad.OvertimeFormatted,
                    Total: ad.TotalFormatted,
                    Note: ad.AdminNote ?? string.Empty
                );
            });

            // ساخت محتوای استاندارد اکسل با حفظ فرمت متنی کد ملی و رنگ‌بندی ردیف‌ها
            string excelHtml = PersonnelSvc.BuildFormattedExcelHtml(
                title: $"{CalendarManager.Translate("PCal_Archive_ModalTitle")} ({periodText})",
                empName: TargetEmployee.FullName ?? "-",
                empCode: TargetEmployee.PersonnelCode ?? "-",
                branchPath: PersonnelSvc.FormatEmployeeCategoryPath(TargetEmployee),
                periodText: periodText,
                totalReg: $"{totalRegMins / 60:00}:{totalRegMins % 60:00}",
                totalOver: $"{totalOverMins / 60:00}:{totalOverMins % 60:00}",
                totalPenalty: $"{totalDedMins / 60:00}:{totalDedMins % 60:00}",
                totalCombined: $"{(totalRegMins + totalOverMins) / 60:00}:{(totalRegMins + totalOverMins) % 60:00}",
                workedDaysText: $"{workedDays} / {expectedDays}",
                isRtl: isRtl,
                cal: CalendarManager,
                rows: excelRows
            );

            // آماده‌سازی نام فایل و اجرای دانلود مستقیم در مرورگر کلاینت
            string fileName = $"FinalSettlement_{TargetEmployee.PersonnelCode}_{TargetYear}_{TargetMonth}.xls";
            string jsDownload = $@"
                var blob = new Blob(['\uFEFF' + {System.Text.Json.JsonSerializer.Serialize(excelHtml)}], {{ type: 'application/vnd.ms-excel;charset=utf-8;' }});
                var link = document.createElement('a');
                link.href = URL.createObjectURL(blob);
                link.download = '{fileName}';
                document.body.appendChild(link);
                link.click();
                document.body.removeChild(link);
            ";

            try
            {
                // ثبت رویداد دریافت خروجی اکسل سند قطعی در تاریخچه اعلانات سرور
                await PersonnelSvc.LogTimesheetActivityAsync(
                    EmployeeId,
                    AdminState.CurrentOnlineAdmin?.Id,
                    "ExportSettlementExcel",
                    "PCal_Monthly_ExportExcelBtn",
                    $"{TargetYear}/{TargetMonth}",
                    "Info"
                );
                await JSRuntime.InvokeVoidAsync("eval", jsDownload);
            }
            catch { }
        }

    }
}
