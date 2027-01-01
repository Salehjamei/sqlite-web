using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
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
        // دریافت نوع تقویم سند از آدرس صفحه در صورت باز شدن از بایگانی اسناد
        [SupplyParameterFromQuery(Name = "cal")]
        public string? QueryCalendarType { get; set; }

        // قفل دائمی نوع تقویم سند بازشده در طول کل نشست صفحه جهت جلوگیری از تغییر به تقویم فعلی شعبه
        private string LockedDocumentCalendarType { get; set; } = string.Empty;

        // اتصال به رویداد تغییر زبان جهت بازرندر آنی صفحه بدون نیاز به رفرش
        protected override void OnInitialized()
        {
            AdminState.OnChange += HandleStateChanged;
        }

        // واکنش به تغییر وضعیت نشست یا زبان بدون دستکاری تقویم قفل‌شده سند
        private async void HandleStateChanged()
        {
            string prevLang = CurrentLanguage;
            await LoadStoredLanguageAndCalendarAsync();

            // بازگردانی اجباری تقویم قفل‌شده سند پس از خواندن زبان از حافظه
            if (CalendarManager == null) CalendarManager = new PCalendar();
            if (!string.IsNullOrWhiteSpace(LockedDocumentCalendarType))
            {
                CalendarManager.CalendarType = LockedDocumentCalendarType;
            }
            CalendarManager.CurrentLanguage = CurrentLanguage;

            if (prevLang != CurrentLanguage)
            {
                await InvokeAsync(StateHasChanged);
            }
        }

        // آزادسازی شنونده رویداد هنگام خروج از صفحه
        public void Dispose()
        {
            AdminState.OnChange -= HandleStateChanged;
        }

        // تزریق سرویس‌های زیرساختی مورد نیاز صفحه سند قطعی
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public EmployeeFinancialService FinancialSvc { get; set; } = default!;
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;
        [Inject] public NavigationManager NavManager { get; set; } = default!;
        [Inject] public IJSRuntime JSRuntime { get; set; } = default!;

        // پارامترهای ورودی شناسه کارمند، سال و ماه از مسیر آدرس صفحه
        [Parameter] public int EmployeeId { get; set; }
        [Parameter] public int TargetYear { get; set; }
        [Parameter] public int TargetMonth { get; set; }

        // مدل‌های نگهداری پرونده کارمند، ماهنامه زنده و وضعیت سند قطعی
        protected Employee? TargetEmployee { get; set; }
        protected PersonnelService.EmployeeMonthlySheetResult? CurrentSheet { get; set; }
        protected EmployeeFinancialService.EmployeeMonthArchiveOverview? Overview { get; set; }
        protected string FormArchiveNote { get; set; } = string.Empty;
        protected List<EmployeeFinancialService.ArchivedDaySnapshot> ArchivedDaysList { get; set; } = new();
        protected string? ExpandedArchivedDate { get; set; }

        // متغیرهای کنترل ویرایش دستی یک روز درون جدول سند قطعی
        protected EmployeeFinancialService.ArchivedDaySnapshot? EditingArchiveDay { get; set; }
        protected string ArchDayStatusType { get; set; } = "Normal";
        protected string ArchDayRegInput { get; set; } = "00:00";
        protected string ArchDayOverInput { get; set; } = "00:00";
        protected string ArchDayNoteInput { get; set; } = string.Empty;

        // متغیرهای کنترل افزودن تردد دستی جدید به یک روز قفل‌شده
        protected string? AddingLogForArchiveDate { get; set; }
        protected string NewArchLogIn { get; set; } = "07:00";
        protected string NewArchLogOut { get; set; } = "17:30";

        // متغیرهای کنترل ویرایش ساعت یک تردد ثبت‌شده درون سند قطعی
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

        // واکشی اطلاعات کارمند، قوانین ساعت کاری، ماهنامه زنده و سند قطعی با حفظ بدون تغییر تقویم ثبت‌شده سند
        private async Task LoadAllPageDataAsync()
        {
            if (EmployeeId <= 0) return;

            // بارگذاری تنظیمات قوانین کاری سرور و اطلاعات پرونده کارمند از دیتابیس
            await AdminState.LoadWorkSettingsAsync();
            TargetEmployee = await PersonnelSvc.GetEmployeeByIdAsync(EmployeeId);
            if (TargetEmployee == null) return;

            // تشخیص و قفل دائمی نوع تقویم سند (اولویت با تقویم ثبت‌شده روی سند قبلی، نه تقویم فعلی شعبه)
            if (string.IsNullOrWhiteSpace(LockedDocumentCalendarType))
            {
                if (!string.IsNullOrWhiteSpace(QueryCalendarType))
                {
                    LockedDocumentCalendarType = QueryCalendarType;
                }
                else
                {
                    var existingAnyCal = await FinancialSvc.FindExistingArchiveByYearMonthAsync(EmployeeId, TargetYear, TargetMonth);
                    LockedDocumentCalendarType = existingAnyCal != null
                        ? existingAnyCal.CalendarType
                        : PersonnelSvc.GetEmployeeOfficialCalendarType(TargetEmployee);
                }
            }

            // اعمال تقویم قفل‌شده سند روی موتور تقویم صفحه پیش از محاسبه ماهنامه و بارگذاری اسنپ‌شات
            if (CalendarManager == null) CalendarManager = new PCalendar();
            CalendarManager.CalendarType = LockedDocumentCalendarType;
            CalendarManager.CurrentLanguage = CurrentLanguage;

            // محاسبه جدول ماهنامه بر اساس تقویم قفل‌شده سند
            CurrentSheet = await PersonnelSvc.GetEmployeeMonthlySheetAsync(
                employeeId: EmployeeId,
                targetYear: TargetYear,
                targetMonth: TargetMonth,
                calManager: CalendarManager,
                settings: AdminState.CurrentSettings
            );

            // بارگذاری وضعیت سند قطعی و ردیف‌های اسنپ‌شات ذخیره‌شده در دیتابیس
            await ReloadArchiveOverviewAsync();
        }
        // بارگذاری مجدد سند قطعی ماهانه و بازگشایی ردیف‌های اسنپ‌شات از JSON با حفظ تقویم قفل‌شده سند
        private async Task ReloadArchiveOverviewAsync()
        {
            // تضمین قفل ماندن نوع تقویم سند هنگام بارگذاری مجدد اسنپ‌شات
            if (CalendarManager == null) CalendarManager = new PCalendar();
            if (!string.IsNullOrWhiteSpace(LockedDocumentCalendarType))
            {
                CalendarManager.CalendarType = LockedDocumentCalendarType;
            }

            // واکشی رکورد سند قطعی از دیتابیس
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

                // تبدیل رشته JSON روزهای قفل‌شده به لیست قابل نمایش در جدول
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

        // ثبت نهایی و قفل کردن جدول کارکرد ماهانه در دیتابیس با حفظ تقویم اولیه سند
        protected async Task SaveSettlementAsync()
        {
            if (EmployeeId <= 0 || CurrentSheet == null) return;

            // تضمین قفل ماندن نوع تقویم سند هنگام صدور یا به‌روزرسانی سند قطعی
            if (CalendarManager == null) CalendarManager = new PCalendar();
            if (!string.IsNullOrWhiteSpace(LockedDocumentCalendarType))
            {
                CalendarManager.CalendarType = LockedDocumentCalendarType;
            }

            // ذخیره یا به‌روزرسانی سند قطعی ماهانه در دیتابیس
            bool ok = await FinancialSvc.SaveOrUpdateMonthlyArchiveOnlyAsync(
                employeeId: EmployeeId,
                targetYear: TargetYear,
                targetMonth: TargetMonth,
                calendarType: CalendarManager.CalendarType,
                currentSheet: CurrentSheet,
                note: FormArchiveNote,
                adminId: AdminState.CurrentOnlineAdmin?.Id
            );

            // بارگذاری مجدد اسنپ‌شات قفل‌شده و نمایش اعلان شیشه‌ای نتیجه عملیات
            if (ok)
            {
                await ReloadArchiveOverviewAsync();
                ShowSettlementToast("SettlementSave", "PCal_Archive_SaveSuccessMsg", isError: false);
            }
            else
            {
                ShowSettlementToast("SettlementSave", "PCal_Archive_SaveErrorMsg", isError: true);
            }
        }

        // تایید دستی اضافه‌کاری انجام‌شده برای یک روز مشخص توسط ادمین و ثبت آن در جمع کل سند قطعی
        protected async Task ApproveDayOvertimeAsync(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            if (Overview?.ExistingArchive == null) return;

            // بازیابی مقدار خام اضافه‌کاری ثبت‌شده در روز و اعمال آن به عنوان اضافه‌کاری قطعی تاییدشده
            int approvedMins = day.RawOvertimeMinutes > 0 ? day.RawOvertimeMinutes : day.OvertimeMinutes;
            day.OvertimeMinutes = approvedMins;
            day.OvertimeFormatted = $"{approvedMins / 60:00}:{approvedMins % 60:00}";
            day.TotalFormatted = $"{(day.RegularMinutes + approvedMins) / 60:00}:{(day.RegularMinutes + approvedMins) % 60:00}";
            day.OvertimeApprovalStatus = "Approved";

            // ذخیره تغییرات در دیتابیس و نمایش اعلان شیشه‌ای تایید
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();

            ShowSettlementToast(
                "OvertimeReview",
                "PCal_Archive_OvertimeApprovedMsg",
                new object[] { day.DayName, day.FormattedDate, day.OvertimeFormatted },
                isError: false
            );
        }

        // رد دستی اضافه‌کاری انجام‌شده برای یک روز مشخص و کسر آن از جمع کل ساعات سند قطعی
        protected async Task RejectDayOvertimeAsync(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            if (Overview?.ExistingArchive == null) return;

            // حفظ مقدار خام اولیه اضافه‌کاری جهت نمایش در سابقه و صفر کردن اضافه‌کاری تاییدشده روز
            if (day.RawOvertimeMinutes == 0 && day.OvertimeMinutes > 0)
            {
                day.RawOvertimeMinutes = day.OvertimeMinutes;
                day.RawOvertimeFormatted = day.OvertimeFormatted;
            }

            day.OvertimeMinutes = 0;
            day.OvertimeFormatted = "00:00";
            day.TotalFormatted = $"{day.RegularMinutes / 60:00}:{day.RegularMinutes % 60:00}";
            day.OvertimeApprovalStatus = "Rejected";

            // ذخیره تغییرات در دیتابیس و نمایش اعلان شیشه‌ای رد اضافه‌کاری
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();

            ShowSettlementToast(
                "OvertimeReview",
                "PCal_Archive_OvertimeRejectedMsg",
                new object[] { day.DayName, day.FormattedDate },
                isError: true
            );
        }

        // افزودن تردد دستی به روز قفل‌شده همراه با کنترل تکراری بودن یا هم‌پوشانی بازه زمانی
        protected async Task AddLogToArchiveDayAsync(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            if (Overview?.ExistingArchive == null) return;

            // بررسی صحت فرمت ساعت و نبود تردد تکراری یا هم‌پوشان در همان روز
            if (!ValidateTimeRangeWithDuplicateCheck(day, NewArchLogIn, NewArchLogOut, null, out string errorKey, out object[]? errorArgs))
            {
                ShowSettlementToast("Validation", errorKey, errorArgs, isError: true);
                return;
            }

            string addedIn = NewArchLogIn.Trim();
            string addedOut = NewArchLogOut.Trim();

            // افزودن ردیف تردد جدید به لیست ترددهای قفل‌شده روز
            day.Logs.Add(new EmployeeFinancialService.ArchivedAttendanceLogSnapshot
            {
                ClockInText = addedIn,
                ClockOutText = addedOut,
                EntrySource = "AdminManual"
            });

            // بازمحاسبه ساعات روز، ذخیره در دیتابیس و صدور اعلان شیشه‌ای موفقیت
            AddingLogForArchiveDate = null;
            ExpandedArchivedDate = day.FormattedDate;
            RecalculateArchivedDayFromLogs(day);
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();

            ShowSettlementToast(
                "SettlementLogEdit",
                "PCal_Archive_LogAddedMsg",
                new object[] { addedIn, addedOut, day.FormattedDate },
                isError: false
            );
        }

        // ذخیره ویرایش ساعت ورود و خروج تردد قفل‌شده همراه با کنترل تکراری بودن یا هم‌پوشانی بازه زمانی
        protected async Task SaveEditArchiveSubLogAsync(EmployeeFinancialService.ArchivedDaySnapshot day, int index)
        {
            if (Overview?.ExistingArchive == null || index < 0 || index >= day.Logs.Count) return;

            // اعتبارسنجی ساعت‌های ویرایش‌شده پیش از ذخیره
            if (!ValidateTimeRangeWithDuplicateCheck(day, EditArchLogIn, EditArchLogOut, index, out string errorKey, out object[]? errorArgs))
            {
                ShowSettlementToast("Validation", errorKey, errorArgs, isError: true);
                return;
            }

            // اعمال ساعت جدید روی تردد و بازمحاسبه کارکرد روز
            day.Logs[index].ClockInText = EditArchLogIn.Trim();
            day.Logs[index].ClockOutText = EditArchLogOut.Trim();
            EditingArchLogIndex = null;

            RecalculateArchivedDayFromLogs(day);
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();

            ShowSettlementToast("SettlementLogEdit", "PCal_Archive_LogEditedMsg", isError: false);
        }

        // بررسی معتبر بودن فرمت ساعت و عدم تکراری بودن یا هم‌پوشانی با سایر ترددهای همان روز
        private bool ValidateTimeRangeWithDuplicateCheck(
            EmployeeFinancialService.ArchivedDaySnapshot day,
            string inStr,
            string outStr,
            int? ignoreIndex,
            out string errorKey,
            out object[]? errorArgs)
        {
            errorKey = string.Empty;
            errorArgs = null;

            if (!TryParseExactMinutes(inStr, out int newStart) || !TryParseExactMinutes(outStr, out int newEnd))
            {
                errorKey = "PCal_Archive_InvalidTimeFormatErr";
                return false;
            }

            if (newEnd <= newStart)
            {
                errorKey = "PCal_Archive_EndBeforeStartErr";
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
                        errorKey = "PCal_Archive_DuplicateTimeErr";
                        errorArgs = new object[] { existing.ClockInText, existing.ClockOutText };
                        return false;
                    }

                    if (newStart < exEnd && newEnd > exStart)
                    {
                        errorKey = "PCal_Archive_OverlapTimeErr";
                        errorArgs = new object[] { inStr, outStr, existing.ClockInText, existing.ClockOutText };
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

        // ذخیره تغییرات دستی اعمال‌شده روی یک روز درون جدول سند قطعی همراه با به‌روزرسانی کسر غیبت
        protected async Task SaveArchiveDayEditAsync()
        {
            if (EditingArchiveDay == null || Overview?.ExistingArchive == null) return;

            // استخراج سقف دقایق موظفی یک روز کاری برای محاسبه دقیق کسر مرخصی بدون حقوق
            var settings = AdminState.CurrentSettings;
            TimeSpan regStart = TimeSpan.TryParse(settings?.RegularStartTime ?? "07:00", out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(settings?.RegularEndTime ?? "17:30", out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            int expectedDayMins = Math.Max(0, (int)(regEnd - regStart).TotalMinutes);

            // محاسبه مقادیر موظفی، اضافه‌کاری و کسر غیبت بر اساس وضعیت انتخاب‌شده روز
            int regMins = ArchDayStatusType == "Normal" ? ParseHHMM(ArchDayRegInput) : 0;
            int overMins = ArchDayStatusType == "Normal" ? ParseHHMM(ArchDayOverInput) : 0;
            int absenceDed = (!EditingArchiveDay.IsHoliday && ArchDayStatusType == "UnpaidLeave") ? expectedDayMins : 0;

            EditingArchiveDay.DayStatusType = ArchDayStatusType;
            EditingArchiveDay.StatusName = ArchDayStatusType == "Normal" ? "ManualOverride" : ArchDayStatusType;
            EditingArchiveDay.RegularMinutes = regMins;
            EditingArchiveDay.RawOvertimeMinutes = overMins;
            EditingArchiveDay.OvertimeMinutes = overMins;
            EditingArchiveDay.OvertimeApprovalStatus = overMins > 0 ? "Approved" : "None";
            EditingArchiveDay.LateDeductionMinutes = 0;
            EditingArchiveDay.AbsenceDeductionMinutes = absenceDed;
            EditingArchiveDay.DeductionMinutes = absenceDed;
            EditingArchiveDay.RegularFormatted = $"{regMins / 60:00}:{regMins % 60:00}";
            EditingArchiveDay.RawOvertimeFormatted = $"{overMins / 60:00}:{overMins % 60:00}";
            EditingArchiveDay.OvertimeFormatted = $"{overMins / 60:00}:{overMins % 60:00}";
            EditingArchiveDay.LatePenaltyFormatted = absenceDed > 0 ? $"{absenceDed / 60:00}:{absenceDed % 60:00}" : "-";
            EditingArchiveDay.TotalFormatted = $"{(regMins + overMins) / 60:00}:{(regMins + overMins) % 60:00}";
            EditingArchiveDay.AdminNote = ArchDayNoteInput;
            EditingArchiveDay.RecordedByAdminInfo = $"{AdminState.CurrentOnlineAdmin?.Username ?? "Admin"} ({DateTime.Now:HH:mm})";
            EditingArchiveDay = null;

            // ذخیره در دیتابیس و نمایش اعلان شیشه‌ای ویرایش روز
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();

            ShowSettlementToast("SettlementDayEdit", "PCal_Archive_DayEditedMsg", isError: false);
        }

        // حذف یک تردد از ریز ترددهای روز قفل‌شده و بازمحاسبه ساعات روز
        protected async Task DeleteArchiveSubLogAsync(EmployeeFinancialService.ArchivedDaySnapshot day, int index)
        {
            if (Overview?.ExistingArchive == null || index < 0 || index >= day.Logs.Count) return;

            // حذف تردد انتخاب‌شده و بازمحاسبه خودکار موظفی، اضافه‌کاری، دیرکرد و غیبت روز
            day.Logs.RemoveAt(index);
            RecalculateArchivedDayFromLogs(day);
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
            await ReloadArchiveOverviewAsync();

            ShowSettlementToast("SettlementLogEdit", "PCal_Archive_LogDeletedMsg", isError: true);
        }
        // بازگشت دقیق به صفحه مبدأ فراخوانی‌کننده یا هدایت به ماهنامه کارمند در صورت باز شدن مستقیم تب
        protected async Task GoBack()
        {
            try
            {
                // بررسی وجود تاریخچه مرورگر جهت بازگشت دقیق به صفحه قبلی
                int historyLen = await JSRuntime.InvokeAsync<int>("eval", "window.history.length");
                if (historyLen > 1)
                {
                    await JSRuntime.InvokeVoidAsync("history.back");
                    return;
                }
            }
            catch { }

            // مسیر جایگزین در صورت باز شدن مستقیم صفحه در تب جدید
            NavManager.NavigateTo($"/admin/monthly-report/{EmployeeId}");
        }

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

        // صدور اعلان شیشه‌ای چندزبانه برای عملیات صفحه سند قطعی کارکرد
        private void ShowSettlementToast(string subCategory, string messageKey, object[]? args = null, bool isError = false)
        {
            TriggerToast(
                category: "Timesheet",
                subCategory: subCategory,
                messageKey: messageKey,
                args: args,
                isError: isError,
                targetEmp: TargetEmployee
            );
        }

        // قالب‌بندی دقایق با پشتیبانی از علامت منفی واقعی برای نمایش کسورات مازاد بر کارکرد
        protected string FormatSignedMinutes(int totalMinutes)
        {
            if (totalMinutes < 0)
            {
                int abs = Math.Abs(totalMinutes);
                return $"-{abs / 60:00}:{abs % 60:00}";
            }
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }

        // محاسبه تفکیک‌شده موظفی، اضافه‌کاری، کسر دیرکرد و کسر غیبت با تهاتر آبشاری و بدون ریست شدن
        protected (string NetRegular, string NetOvertime, string LateDed, string AbsenceDed, string RawOvertime) GetSettlementSummaryMetrics()
        {
            // استخراج سقف دقایق موظفی یک روز کاری از تنظیمات سرور
            var settings = AdminState.CurrentSettings;
            TimeSpan regStart = TimeSpan.TryParse(settings?.RegularStartTime ?? "07:00", out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(settings?.RegularEndTime ?? "17:30", out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            int expectedDayMins = Math.Max(0, (int)(regEnd - regStart).TotalMinutes);

            // حالت اول: محاسبه زنده از روی روزهای سند قطعی صادرشده
            if (ArchivedDaysList.Any())
            {
                int rawReg = ArchivedDaysList.Sum(d => d.RegularMinutes);
                int rawOver = ArchivedDaysList.Sum(d => d.RawOvertimeMinutes > 0 ? d.RawOvertimeMinutes : d.OvertimeMinutes);
                int approvedOver = ArchivedDaysList.Sum(d => d.OvertimeMinutes);

                // محاسبه کسر دیرکرد و کسر غیبت (شامل مرخصی بدون حقوق و روزهای غیبت غیرتعطیل)
                int lateDed = ArchivedDaysList.Sum(d => d.LateDeductionMinutes);
                int absenceDed = ArchivedDaysList.Sum(d =>
                    d.AbsenceDeductionMinutes > 0
                        ? d.AbsenceDeductionMinutes
                        : ((!d.IsHoliday && (d.StatusName == "Absent" || d.StatusName == "UnpaidLeave")) ? expectedDayMins : 0));

                // سازگاری با اسنپ‌شات‌های قدیمی فاقد تفکیک کسورات
                if (lateDed == 0 && absenceDed == 0)
                {
                    lateDed = ArchivedDaysList.Sum(d => d.DeductionMinutes);
                }

                // تهاتر آبشاری کسورات: ابتدا از اضافه‌کاری تاییدشده و باقیمانده از موظفی (حتی منفی) کسر می‌شود
                int totalDed = lateDed + absenceDed;
                int dedFromOver = Math.Min(approvedOver, totalDed);
                int netOver = approvedOver - dedFromOver;
                int netReg = rawReg - (totalDed - dedFromOver);

                return (
                    FormatSignedMinutes(netReg),
                    FormatSignedMinutes(netOver),
                    FormatSignedMinutes(lateDed),
                    FormatSignedMinutes(absenceDed),
                    FormatSignedMinutes(rawOver)
                );
            }

            // حالت دوم: محاسبه از روی ماهنامه پیش‌نویس پیش از صدور سند قطعی
            if (CurrentSheet != null)
            {
                int rawReg = CurrentSheet.Days.Sum(d => d.RegularMinutes);
                int rawOver = CurrentSheet.Days.Sum(d => d.OvertimeMinutes);
                int lateDed = CurrentSheet.Days.Sum(d => d.LatePenaltyDeductedMinutes);
                int absenceDed = CurrentSheet.Days.Sum(d =>
                    d.UnpaidAbsenceDeductedMinutes > 0
                        ? d.UnpaidAbsenceDeductedMinutes
                        : ((!d.IsHoliday && d.Status == PersonnelService.DailySheetStatus.Absent) ? expectedDayMins : 0));

                int totalDed = lateDed + absenceDed;
                int dedFromOver = Math.Min(rawOver, totalDed);
                int netOver = rawOver - dedFromOver;
                int netReg = rawReg - (totalDed - dedFromOver);

                return (
                    FormatSignedMinutes(netReg),
                    FormatSignedMinutes(netOver),
                    FormatSignedMinutes(lateDed),
                    FormatSignedMinutes(absenceDed),
                    FormatSignedMinutes(rawOver)
                );
            }

            return ("00:00", "00:00", "00:00", "00:00", "00:00");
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

        // بازمحاسبه خودکار دقایق موظفی، اضافه‌کاری، دیرکرد و غیبت روز از روی ترددهای سند قطعی بدون ریست شدن وضعیت
        private void RecalculateArchivedDayFromLogs(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            var settings = AdminState.CurrentSettings;
            TimeSpan regStart = TimeSpan.TryParse(settings?.RegularStartTime ?? "07:00", out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(settings?.RegularEndTime ?? "17:30", out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));
            bool isOvertimeEnabled = settings?.EnableOvertimeCalculation ?? true;
            // استخراج فرجه مجاز تاخیر ورود روزانه از تنظیمات قوانین کاری سرور
            int lateGrace = settings?.DeficitThresholdMinutes ?? 15;


            int sStartMins = (int)regStart.TotalMinutes;
            int sEndMins = (int)regEnd.TotalMinutes;
            int expectedDayMins = Math.Max(0, sEndMins - sStartMins);

            double regMins = 0;
            double overMins = 0;
            int firstClockInMins = int.MaxValue;

            // پیمایش تمام ترددهای ثبت‌شده در این روز و تفکیک ساعات موظفی و اضافه‌کاری
            foreach (var lg in day.Logs)
            {
                if (!TryParseExactMinutes(lg.ClockInText, out int cInMins) ||
                    !TryParseExactMinutes(lg.ClockOutText, out int cOutMins) ||
                    cOutMins <= cInMins)
                {
                    continue;
                }

                if (cInMins < firstClockInMins)
                    firstClockInMins = cInMins;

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

            // محاسبه دیرکرد ورود و کسر غیبت بر اساس ترددهای باقیمانده روز
            int lateDedMins = 0;
            int absenceDedMins = 0;

            if (!day.IsHoliday)
            {
                if (firstClockInMins != int.MaxValue)
                {
                    int lateDiff = firstClockInMins - sStartMins;
                    if (lateDiff > lateGrace)
                        lateDedMins = lateDiff;
                }
                else
                {
                    absenceDedMins = expectedDayMins;
                }
            }

            int finalReg = (int)Math.Round(regMins);
            int finalRawOver = isOvertimeEnabled ? (int)Math.Round(overMins) : 0;
            int totalDayDed = lateDedMins + absenceDedMins;

            // حفظ وضعیت تایید اضافه‌کاری در صورت تایید شدن قبلی
            bool keepApproved = day.OvertimeApprovalStatus == "Approved" && finalRawOver > 0;
            int effectiveApprovedOver = keepApproved ? finalRawOver : 0;

            // به‌روزرسانی مقادیر عددی و متنی روز درون اسنپ‌شات سند قطعی
            day.DayStatusType = "Normal";
            day.StatusName = day.Logs.Any()
                ? (finalReg >= expectedDayMins ? "Complete" : "Incomplete")
                : (day.IsHoliday ? "Holiday" : "Absent");
            day.RegularMinutes = finalReg;
            day.RawOvertimeMinutes = finalRawOver;
            day.OvertimeMinutes = effectiveApprovedOver;
            day.OvertimeApprovalStatus = finalRawOver > 0 ? (keepApproved ? "Approved" : "Pending") : "None";
            day.LateDeductionMinutes = lateDedMins;
            day.AbsenceDeductionMinutes = absenceDedMins;
            day.DeductionMinutes = totalDayDed;
            day.RegularFormatted = $"{finalReg / 60:00}:{finalReg % 60:00}";
            day.RawOvertimeFormatted = $"{finalRawOver / 60:00}:{finalRawOver % 60:00}";
            day.OvertimeFormatted = $"{effectiveApprovedOver / 60:00}:{effectiveApprovedOver % 60:00}";
            day.LatePenaltyFormatted = totalDayDed > 0 ? $"{totalDayDed / 60:00}:{totalDayDed % 60:00}" : "-";
            day.TotalFormatted = $"{(finalReg + effectiveApprovedOver) / 60:00}:{(finalReg + effectiveApprovedOver) % 60:00}";
        }

        // تولید و دانلود فایل اکسل رسمی و رنگ‌بندی‌شده از سند قطعی قفل‌شده ماهانه
        protected async Task ExportSettlementExcelAsync()
        {
            if (TargetEmployee == null || !ArchivedDaysList.Any()) return;

            // استخراج ارقام خالص محاسبه‌شده و عنوان دوره زمانی سند
            bool isRtl = CurrentLanguage == "fa" || CurrentLanguage == "ar";
            string periodText = CalendarManager.GetDynamicMonthText(TargetYear, TargetMonth);
            var metrics = GetSettlementSummaryMetrics();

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
                totalReg: metrics.NetRegular,
                totalOver: metrics.NetOvertime,
                totalPenalty: $"{metrics.LateDed} / {metrics.AbsenceDed}",
                totalCombined: metrics.NetRegular,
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
