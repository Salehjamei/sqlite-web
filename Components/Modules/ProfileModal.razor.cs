using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Admin;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل نمایش پروفایل جامع مدیران و پرسنل همراه با ثبت رویداد بازدید و ثبت خطاها در تاریخچه اعلانات
    public partial class ProfileModal : ComponentBase
    {
        // تزریق سرویس وضعیت و مدیریت مدیران جهت واکشی اطلاعات ادمین‌ها و بررسی مجوز بیننده
        [Inject] public AdminStateService AdminState { get; set; } = default!;

        // تزریق سرویس پرسنل جهت واکشی اطلاعات زنده کارمند و قالب‌بندی دسته‌بندی سه‌سطحی
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;

        // تزریق سرویس ثبت خطاهای سیستمی جهت ثبت جزئیات خطاهای احتمالی در جدول اعلانات سرور
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;

        // تزریق سرویس ایزوله اعلانات جهت ثبت رویداد مشاهده پروفایل کارمندان و مدیران در سرور
        [Inject] public NotificationLogService NotifLogSvc { get; set; } = default!;

        // پارامتر کنترل باز یا بسته بودن پنجره مودال پروفایل به صورت دوطرفه
        [Parameter] public bool Show { get; set; } = false;
        [Parameter] public EventCallback<bool> ShowChanged { get; set; }

        // تعیین نوع پروفایل هدف: "Employee" برای پرسنل و "Admin" برای مدیران سیستم
        [Parameter] public string TargetType { get; set; } = "Employee";

        // شناسه عددی رکورد هدف (شناسه کارمند یا شناسه مدیر در دیتابیس)
        [Parameter] public int? TargetId { get; set; }

        // نام کاربری ادمین هدف (جهت جستجو در مواردی که فقط نام کاربری ادمین در لاگ ثبت شده است)
        [Parameter] public string? TargetUsername { get; set; }

        // زبان فعال رابط کاربری و نمونه موتور تقویم پویا جهت نمایش تاریخ ثبت‌نام به زبان و تقویم کاربر
        [Parameter] public string CurrentLanguage { get; set; } = "fa";
        [Parameter] public PCalendar CalendarManager { get; set; } = new();

        // وضعیت‌های داخلی بارگذاری، خطای دسترسی یا عدم وجود کاربر در سیستم
        protected bool IsLoading { get; set; } = false;
        protected string ErrorMessage { get; set; } = string.Empty;

        // نگهداری شیء زنده کارمند یا ادمین واکشی‌شده از سرویس‌ها
        protected Employee? LoadedEmployee { get; set; }
        protected AdminUser? LoadedAdmin { get; set; }

        // نگهداری نام کاربری ادمینی که این پرونده را در سیستم ثبت کرده است
        protected string RegisteredByAdminName { get; set; } = string.Empty;

        // متغیرهای کنترل ویرایش سریع تاریخ شروع همکاری پرسنل در مودال پروفایل
        protected bool IsEditingHireDate { get; set; } = false;
        protected string EditHireYear { get; set; } = string.Empty;
        protected string EditHireMonth { get; set; } = string.Empty;
        protected string EditHireDay { get; set; } = string.Empty;
        protected string HireDateEditError { get; set; } = string.Empty;

        /// <summary>
        /// مجموعه متدهای مدیریت و ویرایش سریع تاریخ شروع همکاری پرسنل در مودال پروفایل
        protected void StartEditProfileHireDate()
        {
            // در صورت بارگذاری نشدن کارمند، عملیات متوقف می‌شود
            if (LoadedEmployee == null) return;

            // پاکسازی پیام خطای قبلی
            HireDateEditError = string.Empty;

            // همگام‌سازی سلکتورهای سال، ماه و روز با تاریخ شروع همکاری فعلی کارمند
            DateTime baseDate = LoadedEmployee.HireDate.Year > 1900 ? LoadedEmployee.HireDate : DateTime.Today;
            CalendarManager.SyncFormCalendarFields(baseDate, baseDate);
            EditHireYear = CalendarManager.ManualInYear ?? string.Empty;
            EditHireMonth = CalendarManager.ManualInMonth ?? string.Empty;
            EditHireDay = CalendarManager.ManualInDay ?? string.Empty;

            // فعال‌سازی حالت ویرایش تاریخ در رابط کاربری
            IsEditingHireDate = true;
        }

        protected async Task SaveProfileHireDateAsync()
        {
            // بررسی وجود کارمند هدف پیش از شروع عملیات ذخیره
            if (LoadedEmployee == null) return;
            HireDateEditError = string.Empty;

            // تبدیل مقادیر انتخاب‌شده از سلکتورهای تقویم فعال به تاریخ استاندارد میلادی
            DateTime selectedDate = CalendarManager.ParseFormFieldsToDateTime(EditHireYear, EditHireMonth, EditHireDay, "12:00").Date;

            // ارسال درخواست به‌روزرسانی تاریخ به سرویس پرسنل همراه با کنترل اولین تردد و مجوز ادمین
            var result = await PersonnelSvc.UpdateEmployeeHireDateAsync(
                employeeId: LoadedEmployee.Id,
                newHireDate: selectedDate,
                calManager: CalendarManager,
                actorAdminId: AdminState.CurrentOnlineAdmin?.Id
            );

            // نمایش پیام خطا در صورت دیرتر بودن تاریخ شروع همکاری از اولین حضور ثبت‌شده کارمند
            if (!result.Success)
            {
                HireDateEditError = string.Format(CalendarManager.Translate("PCal_Emp_HireDateAfterAttendanceErr"), result.ConflictDateFormatted ?? "-");
                return;
            }

            // اعمال تاریخ جدید روی مدل نمایشی پروفایل و بستن کادر ویرایش
            LoadedEmployee.HireDate = selectedDate;
            IsEditingHireDate = false;
        }
        /// مجموعه متدهای مدیریت و ویرایش سریع تاریخ شروع همکاری پرسنل در مودال پروفایل
        /// </summary>
                // نگهداری آخرین شناسه یا نام کاربری بارگذاری‌شده جهت جلوگیری از واکشی‌های تکراری
        private string _lastLoadedKey = string.Empty;

        /// <summary>
        /// مجموعه متدهای پایش پارامترها، واکشی ایمن پروفایل، ثبت رویداد مشاهده و بستن مودال
        protected override async Task OnParametersSetAsync()
        {
            // اگر مودال بسته است، کلید کش داخلی و حالت ویرایش تاریخ بازنشانی می‌شوند
            if (!Show)
            {
                _lastLoadedKey = string.Empty;
                IsEditingHireDate = false;
                return;
            }

            // جلوگیری از واکشی تکراری در صورت تغییر نکردن هدف پروفایل
            string currentKey = $"{TargetType}_{TargetId}_{TargetUsername}";
            if (_lastLoadedKey == currentKey) return;

            _lastLoadedKey = currentKey;
            await LoadProfileDataAsync();
        }

        private async Task LoadProfileDataAsync()
        {
            // فعال‌سازی حالت بارگذاری و پاکسازی داده‌های قبلی مودال
            IsLoading = true;
            ErrorMessage = string.Empty;
            LoadedEmployee = null;
            LoadedAdmin = null;
            RegisteredByAdminName = string.Empty;

            try
            {
                // بررسی احراز هویت بیننده و داشتن حداقل مجوز مدیریتی برای مشاهده جزئیات پروفایل
                var viewer = AdminState.CurrentOnlineAdmin;
                bool hasViewerAccess = viewer != null && (
                    viewer.IsSuperAdmin ||
                    viewer.CanAddEmployee ||
                    viewer.CanEditEmployee ||
                    viewer.CanDeleteEmployee ||
                    viewer.CanViewLocationMap ||
                    viewer.CanManageLocations
                );

                // مسدودسازی نمایش اطلاعات در صورت نداشتن نشست معتبر یا نداشتن مجوز
                if (!hasViewerAccess)
                {
                    ErrorMessage = CalendarManager.Translate("PCal_Profile_NoViewPermission");
                    IsLoading = false;
                    return;
                }

                // حالت اول: بارگذاری پروفایل یک مدیر سیستم
                if (TargetType == "Admin")
                {
                    // فقط سوپر ادمین یا خود همان مدیر مجاز به دیدن جزئیات پروفایل مدیریتی هستند
                    if (!viewer!.IsSuperAdmin && viewer.Id != TargetId && !string.Equals(viewer.Username, TargetUsername, StringComparison.OrdinalIgnoreCase))
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NoViewPermission");
                        IsLoading = false;
                        return;
                    }

                    // واکشی اطلاعات زنده مدیر از طریق سرویس مرکزی مدیران
                    LoadedAdmin = await AdminState.GetAdminProfileByIdOrUsernameAsync(TargetId, TargetUsername);
                    if (LoadedAdmin == null)
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NotFoundError");
                        IsLoading = false;
                        return;
                    }

                    // استخراج نام سوپر ادمین ثبت‌کننده این مدیر از طریق شناسه سازنده
                    if (LoadedAdmin.CreatedByAdminId.HasValue && LoadedAdmin.CreatedByAdminId.Value > 0)
                    {
                        var creatorAdmin = await AdminState.GetAdminProfileByIdOrUsernameAsync(LoadedAdmin.CreatedByAdminId.Value);
                        RegisteredByAdminName = creatorAdmin?.Username ?? $"Admin #{LoadedAdmin.CreatedByAdminId.Value}";
                    }
                    else
                    {
                        // نمایش عنوان «هسته اولیه سیستم» برای سوپر ادمین اولیه سیستم
                        RegisteredByAdminName = CalendarManager.Translate("PCal_Profile_SystemInitialLabel");
                    }

                    // ثبت رویداد مشاهده پروفایل مدیر در تاریخچه اعلانات سرور
                    await RecordProfileViewLogAsync(viewer, isTargetAdmin: true);
                }
                // حالت دوم: بارگذاری پروفایل یک کارمند (پرسنل)
                else
                {
                    if (!TargetId.HasValue || TargetId.Value <= 0)
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NotFoundError");
                        IsLoading = false;
                        return;
                    }

                    // واکشی اطلاعات زنده کارمند از طریق سرویس پرسنل
                    LoadedEmployee = await PersonnelSvc.GetEmployeeByIdAsync(TargetId.Value);
                    if (LoadedEmployee == null)
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NotFoundError");
                        IsLoading = false;
                        return;
                    }

                    // استخراج نام ادمینی که پرونده این کارمند را ثبت کرده است
                    if (LoadedEmployee.CreatedByAdminId.HasValue && LoadedEmployee.CreatedByAdminId.Value > 0)
                    {
                        var creatorAdmin = await AdminState.GetAdminProfileByIdOrUsernameAsync(LoadedEmployee.CreatedByAdminId.Value);
                        RegisteredByAdminName = creatorAdmin?.Username ?? $"Admin #{LoadedEmployee.CreatedByAdminId.Value}";
                    }
                    else
                    {
                        RegisteredByAdminName = "-";
                    }

                    // ثبت رویداد مشاهده پروفایل کارمند در تاریخچه اعلانات سرور
                    await RecordProfileViewLogAsync(viewer!, isTargetAdmin: false);
                }
            }
            catch (Exception ex)
            {
                // ثبت جزئیات دقیق خطای فنی رخ‌داده در جدول اعلانات سرور
                await ErrorLogger.LogBackendErrorAsync(
                    sourceLocation: $"ProfileModal.LoadProfileDataAsync({TargetType}:{TargetId ?? 0}:{TargetUsername})",
                    ex: ex,
                    actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                    actorAdminUsername: AdminState.adminUsername,
                    targetEmp: LoadedEmployee,
                    currentLanguage: CurrentLanguage
                );

                // نمایش پیام خطای فنی در کادر مودال بدون کرش کردن صفحه
                ErrorMessage = $"⚠️ {ex.InnerException?.Message ?? ex.Message}";
            }
            finally
            {
                // پایان حالت بارگذاری در هر شرایطی
                IsLoading = false;
            }
        }

        private async Task RecordProfileViewLogAsync(AdminUser viewer, bool isTargetAdmin)
        {
            // آماده‌سازی اطلاعات زمانی و نام مدیر مشاهده‌کننده جهت ثبت در لاگ
            var now = DateTime.Now;
            string actorName = viewer.Username;
            string coloredActor = $"<span style='color: #dc3545; font-weight: 900;'>«{actorName}»</span>";
            var pCal = new PCalendar { CurrentLanguage = "fa" };

            // حالت اول: ثبت لاگ بازدید از پروفایل یک مدیر سیستم
            if (isTargetAdmin && LoadedAdmin != null)
            {
                string coloredTarget = $"<span style='color: #0d6efd; font-weight: 900;'>«{LoadedAdmin.Username}»</span>";
                var args = new object[] { coloredActor, coloredTarget };
                string cleanMsg = Regex.Replace(string.Format(pCal.Translate("PCal_Profile_ViewAdminLog"), args), "<.*?>", string.Empty);

                await NotifLogSvc.AddLogAsync(new AdminNotificationLog
                {
                    Category = "Security",
                    SubCategory = "ProfileView",
                    MessageKey = "PCal_Profile_ViewAdminLog",
                    MessageArgs = JsonSerializer.Serialize(args),
                    Message = cleanMsg,
                    NotificationType = "Info",
                    CreatedAt = now,
                    CreatedDate = now.ToString("yyyy-MM-dd"),
                    CreatedTime = now.ToString("HH:mm:ss"),
                    AdminId = viewer.Id,
                    AdminUsername = actorName,
                    EmployeeFullName = "-",
                    EmployeePersonnelCode = "-",
                    EmployeePhone = "-"
                });
            }
            // حالت دوم: ثبت لاگ بازدید از پروفایل یک کارمند
            else if (!isTargetAdmin && LoadedEmployee != null)
            {
                string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{LoadedEmployee.FullName}»</span>";
                var args = new object[] { coloredActor, coloredEmp };
                string cleanMsg = Regex.Replace(string.Format(pCal.Translate("PCal_Profile_ViewEmpLog"), args), "<.*?>", string.Empty);

                await NotifLogSvc.AddLogAsync(new AdminNotificationLog
                {
                    Category = "AdminPanel",
                    SubCategory = "ProfileView",
                    MessageKey = "PCal_Profile_ViewEmpLog",
                    MessageArgs = JsonSerializer.Serialize(args),
                    Message = cleanMsg,
                    NotificationType = "Info",
                    CreatedAt = now,
                    CreatedDate = now.ToString("yyyy-MM-dd"),
                    CreatedTime = now.ToString("HH:mm:ss"),
                    AdminId = viewer.Id,
                    AdminUsername = actorName,
                    EmployeeId = LoadedEmployee.Id,
                    EmployeeFullName = LoadedEmployee.FullName,
                    EmployeePersonnelCode = LoadedEmployee.PersonnelCode,
                    EmployeePhone = LoadedEmployee.Phone ?? "-"
                });
            }
        }

        protected async Task CloseModalAsync()
        {
            // بستن مودال، لغو حالت ویرایش تاریخ و پاکسازی کش داخلی
            Show = false;
            IsEditingHireDate = false;
            _lastLoadedKey = string.Empty;
            await ShowChanged.InvokeAsync(false);
        }
        /// مجموعه متدهای پایش پارامترها، واکشی ایمن پروفایل، ثبت رویداد مشاهده و بستن مودال
        /// </summary>
    }
}
