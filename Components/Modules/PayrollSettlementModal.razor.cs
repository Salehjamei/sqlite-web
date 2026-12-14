using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل حساب‌وکتاب مالی، تسویه حقوق، ثبت مساعده و نمایش/ویرایش سند قطعی قفل‌شده ماهانه
    public partial class PayrollSettlementModal : ComponentBase
    {
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public EmployeeFinancialService FinancialSvc { get; set; } = default!;

        [Parameter] public bool Show { get; set; } = false;
        [Parameter] public EventCallback<bool> ShowChanged { get; set; }
        [Parameter] public int EmployeeId { get; set; }
        [Parameter] public int TargetYear { get; set; }
        [Parameter] public int TargetMonth { get; set; }
        [Parameter] public PersonnelService.EmployeeMonthlySheetResult? CurrentSheet { get; set; }
        [Parameter] public string CurrentLanguage { get; set; } = "fa";
        [Parameter] public PCalendar CalendarManager { get; set; } = new();
        [Parameter] public EventCallback OnSavedSuccessfully { get; set; }

        protected EmployeeFinancialService.EmployeeMonthFinancialOverview? Overview { get; set; }
        protected decimal FormApprovedSalary { get; set; } = 0m;
        protected decimal FormNewAdvanceTaken { get; set; } = 0m;
        protected decimal FormDebtDeducted { get; set; } = 0m;
        protected string FormArchiveNote { get; set; } = string.Empty;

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

        private string _loadedKey = string.Empty;

        // محاسبات زنده مالی مودال
        protected decimal BaseDebtBeforeThisArchive => Math.Max(0m,
            (Overview?.CurrentTotalCompanyDebt ?? 0m)
            - (Overview?.MonthAdvancesTaken ?? 0m)
            + (Overview?.MonthDebtRepaid ?? 0m));

        protected decimal TotalDebtWithNewAdvance => BaseDebtBeforeThisArchive + FormNewAdvanceTaken;
        protected decimal CalculatedNetSalaryPaid => Math.Max(0m, FormApprovedSalary - FormDebtDeducted);
        protected decimal CalculatedRemainingDebt => Math.Max(0m, TotalDebtWithNewAdvance - FormDebtDeducted);

        protected void ToggleArchivedDayLogs(string formattedDate)
        {
            ExpandedArchivedDate = (ExpandedArchivedDate == formattedDate) ? null : formattedDate;
        }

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

        /// <summary>
        /// مجموعه متدهای بارگذاری وضعیت مالی، بازیابی جدول سند قفل‌شده، ذخیره و بستن مودال
        protected override async Task OnParametersSetAsync()
        {
            if (!Show)
            {
                _loadedKey = string.Empty;
                ExpandedArchivedDate = null;
                EditingArchiveDay = null;
                AddingLogForArchiveDate = null;
                EditingArchLogIndex = null;
                return;
            }

            string key = $"{EmployeeId}_{TargetYear}_{TargetMonth}_{CalendarManager.CalendarType}";
            if (_loadedKey == key) return;
            _loadedKey = key;

            Overview = await FinancialSvc.GetEmployeeMonthFinancialOverviewAsync(
                employeeId: EmployeeId,
                targetYear: TargetYear,
                targetMonth: TargetMonth,
                calendarType: CalendarManager.CalendarType
            );

            ArchivedDaysList = new();
            ExpandedArchivedDate = null;

            if (Overview.ExistingArchive != null)
            {
                FormNewAdvanceTaken = Overview.MonthAdvancesTaken;
                FormDebtDeducted = Overview.MonthDebtRepaid;
                FormApprovedSalary = Overview.MonthSalaryPaid + Overview.MonthDebtRepaid;
                FormArchiveNote = Overview.ExistingArchive.ArchiveNote ?? string.Empty;

                if (!string.IsNullOrWhiteSpace(Overview.ExistingArchive.FrozenDailySnapshotJson))
                {
                    try
                    {
                        ArchivedDaysList = JsonSerializer.Deserialize<List<EmployeeFinancialService.ArchivedDaySnapshot>>(
                            Overview.ExistingArchive.FrozenDailySnapshotJson) ?? new();
                    }
                    catch { }
                }
            }
            else
            {
                FormApprovedSalary = 0m;
                FormNewAdvanceTaken = 0m;
                FormDebtDeducted = 0m;
                FormArchiveNote = string.Empty;
            }
        }

        protected async Task SaveSettlementAsync()
        {
            if (EmployeeId <= 0 || CurrentSheet == null) return;

            bool ok = await FinancialSvc.SaveOrUpdateMonthlyArchiveAndPayrollAsync(
                employeeId: EmployeeId,
                targetYear: TargetYear,
                targetMonth: TargetMonth,
                calendarType: CalendarManager.CalendarType,
                currentSheet: CurrentSheet,
                approvedMonthSalary: FormApprovedSalary,
                newAdvanceTaken: FormNewAdvanceTaken,
                debtDeductedThisMonth: FormDebtDeducted,
                note: FormArchiveNote,
                adminId: AdminState.CurrentOnlineAdmin?.Id
            );

            if (ok)
            {
                await CloseModalAsync();
                await OnSavedSuccessfully.InvokeAsync();
            }
        }

        protected async Task CloseModalAsync()
        {
            Show = false;
            _loadedKey = string.Empty;
            EditingArchiveDay = null;
            AddingLogForArchiveDate = null;
            EditingArchLogIndex = null;
            await ShowChanged.InvokeAsync(false);
        }
        /// مجموعه متدهای بارگذاری وضعیت مالی، بازیابی جدول سند قفل‌شده، ذخیره و بستن مودال
        /// </summary>

        /// <summary>
        /// مجموعه متدهای ویرایش مستقیم روزها، مرخصی‌ها و افزودن/ویرایش/حذف تردد درون جدول سند قفل‌شده
        protected void StartEditArchiveDay(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            EditingArchiveDay = day;
            ArchDayStatusType = string.IsNullOrWhiteSpace(day.DayStatusType) ? "Normal" : day.DayStatusType;
            ArchDayRegInput = day.RegularFormatted;
            ArchDayOverInput = day.OvertimeFormatted;
            ArchDayNoteInput = day.AdminNote ?? string.Empty;
        }

        protected async Task SaveArchiveDayEditAsync()
        {
            if (EditingArchiveDay == null || Overview?.ExistingArchive == null) return;

            int regMins = ArchDayStatusType == "Normal" ? ParseHHMM(ArchDayRegInput) : 0;
            int overMins = ArchDayStatusType == "Normal" ? ParseHHMM(ArchDayOverInput) : 0;

            EditingArchiveDay.DayStatusType = ArchDayStatusType;
            EditingArchiveDay.StatusName = ArchDayStatusType == "Normal" ? "ManualOverride" : ArchDayStatusType;
            EditingArchiveDay.RegularMinutes = regMins;
            EditingArchiveDay.OvertimeMinutes = overMins;
            EditingArchiveDay.RegularFormatted = $"{regMins / 60:00}:{regMins % 60:00}";
            EditingArchiveDay.OvertimeFormatted = $"{overMins / 60:00}:{overMins % 60:00}";
            EditingArchiveDay.TotalFormatted = $"{(regMins + overMins) / 60:00}:{(regMins + overMins) % 60:00}";
            EditingArchiveDay.AdminNote = ArchDayNoteInput;

            EditingArchiveDay = null;
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
        }

        protected async Task AddLogToArchiveDayAsync(EmployeeFinancialService.ArchivedDaySnapshot day)
        {
            if (Overview?.ExistingArchive == null) return;
            day.Logs.Add(new EmployeeFinancialService.ArchivedAttendanceLogSnapshot
            {
                ClockInText = NewArchLogIn,
                ClockOutText = NewArchLogOut,
                EntrySource = "AdminManual"
            });
            AddingLogForArchiveDate = null;
            ExpandedArchivedDate = day.FormattedDate;
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
        }

        protected async Task SaveEditArchiveSubLogAsync(EmployeeFinancialService.ArchivedDaySnapshot day, int index)
        {
            if (Overview?.ExistingArchive == null || index < 0 || index >= day.Logs.Count) return;
            day.Logs[index].ClockInText = EditArchLogIn;
            day.Logs[index].ClockOutText = EditArchLogOut;
            EditingArchLogIndex = null;
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
        }

        protected async Task DeleteArchiveSubLogAsync(EmployeeFinancialService.ArchivedDaySnapshot day, int index)
        {
            if (Overview?.ExistingArchive == null || index < 0 || index >= day.Logs.Count) return;
            day.Logs.RemoveAt(index);
            await FinancialSvc.UpdateArchivedDaysSnapshotAsync(Overview.ExistingArchive.Id, ArchivedDaysList, AdminState.CurrentOnlineAdmin?.Id);
        }

        private int ParseHHMM(string txt)
        {
            var p = (txt ?? "").Trim().Split(':');
            if (p.Length == 2 && int.TryParse(p[0], out int h) && int.TryParse(p[1], out int m))
                return Math.Max(0, h * 60 + m);
            return 0;
        }
        /// مجموعه متدهای ویرایش مستقیم روزها، مرخصی‌ها و افزودن/ویرایش/حذف تردد درون جدول سند قفل‌شده
        /// </summary>
    }
}
