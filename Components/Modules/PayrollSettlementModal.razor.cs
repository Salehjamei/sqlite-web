using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل حساب‌وکتاب، نمایش بدهی کل، ثبت مساعده و صدور/ویرایش تک‌سند قطعی ماهانه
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

        private string _loadedKey = string.Empty;

        // محاسبه بدهی پایه کارمند خارج از مساعده و بازپرداخت فعلی این سند
        protected decimal BaseDebtBeforeThisArchive => Math.Max(0m,
            (Overview?.CurrentTotalCompanyDebt ?? 0m)
            - (Overview?.MonthAdvancesTaken ?? 0m)
            + (Overview?.MonthDebtRepaid ?? 0m));

        // محاسبه جمع کل بدهی کارمند (شامل بدهی کل سیستم + مساعده جدید این فرم)
        protected decimal TotalDebtWithNewAdvance => BaseDebtBeforeThisArchive + FormNewAdvanceTaken;

        // محاسبه خالص حقوق پرداختی و مانده بدهی منتقل‌شده به ماه بعد
        protected decimal CalculatedNetSalaryPaid => Math.Max(0m, FormApprovedSalary - FormDebtDeducted);
        protected decimal CalculatedRemainingDebt => Math.Max(0m, TotalDebtWithNewAdvance - FormDebtDeducted);

        /// <summary>
        /// مجموعه متدهای بارگذاری وضعیت مالی، ذخیره سند تسویه و بستن ماژول حساب‌وکتاب
        protected override async Task OnParametersSetAsync()
        {
            if (!Show)
            {
                _loadedKey = string.Empty;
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

            if (Overview.ExistingArchive != null)
            {
                FormNewAdvanceTaken = Overview.MonthAdvancesTaken;
                FormDebtDeducted = Overview.MonthDebtRepaid;
                FormApprovedSalary = Overview.MonthSalaryPaid + Overview.MonthDebtRepaid;
                FormArchiveNote = Overview.ExistingArchive.ArchiveNote ?? string.Empty;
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
            await ShowChanged.InvokeAsync(false);
        }
        /// مجموعه متدهای بارگذاری وضعیت مالی، ذخیره سند تسویه و بستن ماژول حساب‌وکتاب
        /// </summary>
    }
}
