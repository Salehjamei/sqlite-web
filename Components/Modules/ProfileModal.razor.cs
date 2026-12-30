using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Admin;
using sqlite_web.Components.Models.Calendar;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components.Forms;


namespace sqlite_web.Components.Modules
{
    // ماژول مستقل نمایش پروفایل شیشه‌ای مدیران و پرسنل همراه با ویرایش سریع و دسترسی مستقیم به صفحات کارمند
    public partial class ProfileModal : AppBaseComponent

    {
        // تزریق سرویس وضعیت و امنیت مدیران
        [Inject] public AdminStateService AdminState { get; set; } = default!;

        // تزریق سرویس پرسنل جهت واکشی اطلاعات زنده، دسته‌بندی‌ها و به‌روزرسانی پرونده کارمند
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;

        // تزریق سرویس ثبت خطاهای سیستمی در تاریخچه اعلانات
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;

        // تزریق سرویس تاریخچه اعلانات مدیریتی
        [Inject] public NotificationLogService NotifLogSvc { get; set; } = default!;

        // تزریق سرویس ناوبری جهت هدایت مستقیم به صفحات اختصاصی کارمند
        [Inject] public NavigationManager NavManager { get; set; } = default!;

        // کنترل باز یا بسته بودن مودال پروفایل به صورت دوطرفه
        [Parameter] public bool Show { get; set; } = false;
        [Parameter] public EventCallback<bool> ShowChanged { get; set; }

        // تعیین نوع پروفایل هدف ("Employee" یا "Admin")
        [Parameter] public string TargetType { get; set; } = "Employee";

        // شناسه رکورد هدف در دیتابیس
        [Parameter] public int? TargetId { get; set; }

        // نام کاربری ادمین هدف در صورت جستجو با نام کاربری
        [Parameter] public string? TargetUsername { get; set; }
        // رویداد اختیاری جهت باز کردن مستقیم کارنامه تفکیکی از صفحه والد
        [Parameter] public EventCallback<Employee> OnOpenReportCard { get; set; }
        // رویداد اطلاع‌رسانی به صفحه والد جهت تازه‌سازی فوری جدول پس از ویرایش پروفایل
        [Parameter] public EventCallback OnProfileUpdated { get; set; }

        // تزریق سرویس متمرکز ذخیره‌سازی و فشرده‌سازی تصاویر
        [Inject] public ImageStorageService ImageStorage { get; set; } = default!;
        // متغیرهای کنترل ویرایش سریع مشخصات هویتی (نام، کد ملی و شماره تماس) در پروفایل
        protected bool IsEditingBasicInfo { get; set; } = false;
        protected string EditFullName { get; set; } = string.Empty;
        protected string EditPersonnelCode { get; set; } = string.Empty;
        protected string EditPhone { get; set; } = string.Empty;
        protected string BasicInfoEditError { get; set; } = string.Empty;

        // فعال‌سازی حالت ویرایش مشخصات هویتی کارمند
        protected void StartEditBasicInfo()
        {
            if (LoadedEmployee == null) return;
            BasicInfoEditError = string.Empty;
            EditFullName = LoadedEmployee.FullName ?? string.Empty;
            EditPersonnelCode = LoadedEmployee.PersonnelCode ?? string.Empty;
            EditPhone = LoadedEmployee.Phone ?? string.Empty;
            IsEditingBasicInfo = true;
        }
     
        //  اعلان شیشه‌ای استاندارد برنامه و ثبت رویداد ویرایش پروفایل در تاریخچه اعلانات سرور
        protected void TriggerProfileToast(string subCategory, string messageKey, object[]? args = null, bool isError = false)
        {
            var now = DateTime.Now;
            TriggerToast(
                category: "AdminPanel",
                subCategory: subCategory,
                messageKey: messageKey,
                args: args,
                isError: isError,
                targetEmp: LoadedEmployee,
                eventDate: now.ToString("yyyy-MM-dd"),
                eventTime: now.ToString("HH:mm:ss")
            );
        }


        // ذخیره مشخصات هویتی جدید کارمند با کنترل اعتبار ورودی‌ها، تکراری نبودن کد ملی و ثبت اعلان در سرور
        protected async Task SaveBasicInfoAsync()
        {
            // توقف عملیات در صورت بارگذاری نشدن پرونده کارمند هدف
            if (LoadedEmployee == null) return;

            // پاکسازی پیام خطای قبلی پیش از آغاز اعتبارسنجی جدید
            BasicInfoEditError = string.Empty;

            // بررسی خالی نبودن نام و عبور نکردن از سقف ۴۰ کاراکتر مجاز
            if (string.IsNullOrWhiteSpace(EditFullName) || EditFullName.Length > 40)
            {
                BasicInfoEditError = CalendarManager.Translate("PCal_AdminPanel_ErrNameLength");
                return;
            }

            // بررسی طول مجاز کد ملی/پرسنلی بین ۱۰ تا ۲۰ رقم
            if (string.IsNullOrWhiteSpace(EditPersonnelCode) || EditPersonnelCode.Length < 10 || EditPersonnelCode.Length > 20)
            {
                BasicInfoEditError = CalendarManager.Translate("PCal_AdminPanel_ErrCodeLength");
                return;
            }

            // استعلام غیرتکراری بودن کد ملی جدید در بانک اطلاعاتی با نادیده گرفتن رکورد همین کارمند
            if (await PersonnelSvc.IsPersonnelCodeDuplicateAsync(EditPersonnelCode, LoadedEmployee.Id))
            {
                BasicInfoEditError = CalendarManager.Translate("PCal_AdminPanel_DuplicateCodeEdit");
                return;
            }

            try
            {
                // فراخوانی سرویس ایزوله پرسنل جهت به‌روزرسانی مشخصات هویتی با بررسی مجوز ویرایش ادمین
                var updated = await PersonnelSvc.SaveOrUpdateEmployeeAsync(
                    editingId: LoadedEmployee.Id,
                    fullName: EditFullName.Trim(),
                    phone: EditPhone?.Trim() ?? string.Empty,
                    personnelCode: EditPersonnelCode.Trim(),
                    imagePath: LoadedEmployee.ImagePath,
                    isHiddenFromKiosk: LoadedEmployee.IsHiddenFromKiosk,
                    mainCatId: LoadedEmployee.MainCategoryId,
                    sub1CatId: LoadedEmployee.SubCategory1Id,
                    sub2CatId: LoadedEmployee.SubCategory2Id,
                    actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                    hireDate: LoadedEmployee.HireDate
                );

                // همگام‌سازی مدل نمایشی پروفایل، تازه‌سازی جدول والد و ثبت رویداد در تاریخچه اعلانات
                if (updated.SavedEmployee != null)
                {
                    LoadedEmployee.FullName = EditFullName.Trim();
                    LoadedEmployee.PersonnelCode = EditPersonnelCode.Trim();
                    LoadedEmployee.Phone = EditPhone?.Trim() ?? string.Empty;

                    // اطلاع‌رسانی به وضعیت مرکزی برنامه و جدول پرسنل جهت نمایش آنی تغییرات
                    AdminState.RefreshUIState();
                    if (OnProfileUpdated.HasDelegate)
                        await OnProfileUpdated.InvokeAsync();

                    // قالب‌بندی نام پرسنل و مدیر تغییر‌دهنده جهت نمایش و ذخیره در تاریخچه اعلانات
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{LoadedEmployee.FullName}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{AdminState.CurrentOnlineAdmin?.Username ?? "Admin"}»</span>";
                    TriggerProfileToast("ProfileEditBasic", "PCal_Profile_EditBasicInfoLog", new object[] { coloredEmp, coloredAdmin });
                }

                // بستن کادر ویرایش مشخصات هویتی پس از ذخیره موفق
                IsEditingBasicInfo = false;
            }
            catch (Exception ex)
            {
                // ثبت خطای احتمالی زمان اجرا در سرویس لاگر مرکزی سرور
                await ErrorLogger.LogBackendErrorAsync("ProfileModal.SaveBasicInfoAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, LoadedEmployee, CurrentLanguage);
            }
        }


        // پرچم نمایش وضعیت در حال بارگذاری تصویر جدید پروفایل
        protected bool IsUploadingAvatar { get; set; } = false;

        // آپلود، فشرده‌سازی و ذخیره فوری تصویر جدید پروفایل کارمند در دیتابیس
        protected async Task HandleProfileAvatarUploadAsync(InputFileChangeEventArgs e)
        {
            if (LoadedEmployee == null || e.File == null) return;

            bool canEditEmp = AdminState.isCurrentUserSuperAdmin || (AdminState.CurrentOnlineAdmin?.CanEditEmployee ?? false);
            if (!canEditEmp) return;

            IsUploadingAvatar = true;
            try
            {
                var uploadResult = await ImageStorage.SaveCompressedImageAsync(
                    file: e.File,
                    subFolder: "employees",
                    filePrefix: "emp",
                    previousImageUrl: LoadedEmployee.ImagePath,
                    currentLanguage: CurrentLanguage,
                    actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                    actorAdminUsername: AdminState.adminUsername
                );

                // در صورت نامعتبر بودن فرمت (مانند انتخاب ویدیو) یا حجم فایل، نمایش اعلان شیشه‌ای خطا و ثبت در اعلانات
                if (!uploadResult.Success)
                {
                    string errKey = string.IsNullOrWhiteSpace(uploadResult.ErrorKey)
                        ? "PCal_AdminModal_ImageFormatError"
                        : uploadResult.ErrorKey;

                    TriggerProfileToast("ProfileEditAvatarError", errKey, null, isError: true);
                    return;
                }

                var updated = await PersonnelSvc.SaveOrUpdateEmployeeAsync(
                    editingId: LoadedEmployee.Id,
                    fullName: LoadedEmployee.FullName,
                    phone: LoadedEmployee.Phone,
                    personnelCode: LoadedEmployee.PersonnelCode,
                    imagePath: uploadResult.ImageUrl,
                    isHiddenFromKiosk: LoadedEmployee.IsHiddenFromKiosk,
                    mainCatId: LoadedEmployee.MainCategoryId,
                    sub1CatId: LoadedEmployee.SubCategory1Id,
                    sub2CatId: LoadedEmployee.SubCategory2Id,
                    actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                    hireDate: LoadedEmployee.HireDate
                );

                if (updated.SavedEmployee != null)
                {
                    LoadedEmployee.ImagePath = uploadResult.ImageUrl;
                    AdminState.RefreshUIState();

                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{LoadedEmployee.FullName}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{AdminState.CurrentOnlineAdmin?.Username ?? "Admin"}»</span>";
                    TriggerProfileToast("ProfileEditAvatar", "PCal_Profile_EditAvatarLog", new object[] { coloredEmp, coloredAdmin });

                    if (OnProfileUpdated.HasDelegate)
                        await OnProfileUpdated.InvokeAsync();
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("ProfileModal.HandleProfileAvatarUploadAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, LoadedEmployee, CurrentLanguage);
                TriggerProfileToast("ProfileEditAvatarError", "PCal_AdminModal_ImageFormatError", null, isError: true);
            }
            finally
            {
                IsUploadingAvatar = false;
            }
        }


        // وضعیت‌های بارگذاری و پیام خطای سطح دسترسی
        protected bool IsLoading { get; set; } = false;
        protected string ErrorMessage { get; set; } = string.Empty;

        // نگهداری موجودیت زنده کارمند یا مدیر بارگذاری‌شده
        protected Employee? LoadedEmployee { get; set; }
        protected AdminUser? LoadedAdmin { get; set; }

        // نام کاربری ادمین ثبت‌کننده پرونده
        protected string RegisteredByAdminName { get; set; } = string.Empty;

        // متغیرهای کنترل ویرایش سریع تاریخ شروع همکاری در پروفایل
        protected bool IsEditingHireDate { get; set; } = false;
        protected string EditHireYear { get; set; } = string.Empty;
        protected string EditHireMonth { get; set; } = string.Empty;
        protected string EditHireDay { get; set; } = string.Empty;
        protected string HireDateEditError { get; set; } = string.Empty;

        // متغیرهای کنترل ویرایش سریع دسته‌بندی سه‌سطحی کارمند درون پروفایل
        protected bool IsEditingCategory { get; set; } = false;
        protected List<PersonnelCategory> AllCategories { get; set; } = new();
        protected int EditMainCatId { get; set; } = 0;
        protected int EditSub1CatId { get; set; } = 0;
        protected int EditSub2CatId { get; set; } = 0;

        // فعال‌سازی حالت ویرایش دسته‌بندی سه‌سطحی کارمند
        protected async Task StartEditProfileCategoryAsync()
        {
            if (LoadedEmployee == null) return;

            if (!AllCategories.Any())
            {
                AllCategories = await PersonnelSvc.GetAllCategoriesAsync();
            }

            EditMainCatId = LoadedEmployee.MainCategoryId ?? 0;
            EditSub1CatId = LoadedEmployee.SubCategory1Id ?? 0;
            EditSub2CatId = LoadedEmployee.SubCategory2Id ?? 0;
            IsEditingCategory = true;
        }

        // ذخیره دسته‌بندی سه‌سطحی جدید کارمند در دیتابیس با بررسی مجوز ویرایش
        protected async Task SaveProfileCategoryAsync()
        {
            if (LoadedEmployee == null) return;

            try
            {
                var updated = await PersonnelSvc.SaveOrUpdateEmployeeAsync(
                    editingId: LoadedEmployee.Id,
                    fullName: LoadedEmployee.FullName,
                    phone: LoadedEmployee.Phone,
                    personnelCode: LoadedEmployee.PersonnelCode,
                    imagePath: LoadedEmployee.ImagePath,
                    isHiddenFromKiosk: LoadedEmployee.IsHiddenFromKiosk,
                    mainCatId: EditMainCatId > 0 ? EditMainCatId : null,
                    sub1CatId: EditSub1CatId > 0 ? EditSub1CatId : null,
                    sub2CatId: EditSub2CatId > 0 ? EditSub2CatId : null,
                    actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                    hireDate: LoadedEmployee.HireDate
                );

                if (updated.SavedEmployee != null)
                {
                    LoadedEmployee = await PersonnelSvc.GetEmployeeByIdAsync(LoadedEmployee.Id);
                    AdminState.RefreshUIState();
                    string newPath = LoadedEmployee != null ? PersonnelSvc.FormatEmployeeCategoryPath(LoadedEmployee) : "-";
                    string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{LoadedEmployee?.FullName ?? "-"}»</span>";
                    string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{AdminState.CurrentOnlineAdmin?.Username ?? "Admin"}»</span>";
                    TriggerProfileToast("ProfileEditCategory", "PCal_Profile_EditCategoryLog", new object[] { coloredEmp, newPath, coloredAdmin });
                    if (OnProfileUpdated.HasDelegate)
                        await OnProfileUpdated.InvokeAsync();
                }

                IsEditingCategory = false;
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("ProfileModal.SaveProfileCategoryAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, LoadedEmployee, CurrentLanguage);
            }
        }

        // فعال‌سازی حالت ویرایش تاریخ شروع همکاری پرسنل
        protected void StartEditProfileHireDate()
        {
            if (LoadedEmployee == null) return;
            HireDateEditError = string.Empty;

            DateTime baseDate = LoadedEmployee.HireDate.Year > 1900 ? LoadedEmployee.HireDate : DateTime.Today;
            CalendarManager.SyncFormCalendarFields(baseDate, baseDate);
            EditHireYear = CalendarManager.ManualInYear ?? string.Empty;
            EditHireMonth = CalendarManager.ManualInMonth ?? string.Empty;
            EditHireDay = CalendarManager.ManualInDay ?? string.Empty;

            IsEditingHireDate = true;
        }

        // ذخیره تاریخ جدید شروع همکاری پرسنل پس از بررسی مجوز و اولین تردد
        protected async Task SaveProfileHireDateAsync()
        {
            if (LoadedEmployee == null) return;
            HireDateEditError = string.Empty;

            DateTime selectedDate = CalendarManager.ParseFormFieldsToDateTime(EditHireYear, EditHireMonth, EditHireDay, "12:00").Date;

            var result = await PersonnelSvc.UpdateEmployeeHireDateAsync(
                employeeId: LoadedEmployee.Id,
                newHireDate: selectedDate,
                calManager: CalendarManager,
                actorAdminId: AdminState.CurrentOnlineAdmin?.Id
            );

            if (!result.Success)
            {
                HireDateEditError = string.Format(CalendarManager.Translate("PCal_Emp_HireDateAfterAttendanceErr"), result.ConflictDateFormatted ?? "-");
                return;
            }

            LoadedEmployee.HireDate = selectedDate;
            IsEditingHireDate = false;
            AdminState.RefreshUIState();
            string formattedHire = CalendarManager.GetDynamicFormattedDate(selectedDate);
            string coloredEmp = $"<span style='color: #0d6efd; font-weight: 900;'>«{LoadedEmployee.FullName}»</span>";
            string coloredAdmin = $"<span style='color: #dc3545; font-weight: 900;'>«{AdminState.CurrentOnlineAdmin?.Username ?? "Admin"}»</span>";
            TriggerProfileToast("ProfileEditHireDate", "PCal_Profile_EditHireDateLog", new object[] { coloredEmp, formattedHire, coloredAdmin });
            if (OnProfileUpdated.HasDelegate)
                await OnProfileUpdated.InvokeAsync();

        }

        // هدایت مستقیم به صفحه ماهنامه جامع کارمند
        protected async Task NavigateToEmployeeMonthlyReportAsync()
        {
            if (LoadedEmployee == null) return;
            int empId = LoadedEmployee.Id;
            await CloseModalAsync();
            NavManager.NavigateTo($"/admin/monthly-report/{empId}");
        }

        // هدایت مستقیم به صفحه ثبت نهایی کارکرد ماهانه بر اساس آخرین ماه حضور کارمند
        protected async Task NavigateToEmployeeFinalArchiveAsync()
        {
            if (LoadedEmployee == null) return;
            int empId = LoadedEmployee.Id;

            DateTime? latestAtt = await PersonnelSvc.GetLatestAttendanceDateAsync(empId);
            DateTime baseDate = latestAtt ?? DateTime.Today;

            CalendarManager.SyncFormCalendarFields(baseDate, baseDate);
            int targetYear = int.TryParse(CalendarManager.ManualInYear, out int y) ? y : DateTime.Today.Year;
            int targetMonth = int.TryParse(CalendarManager.ManualInMonth, out int m) ? m : DateTime.Today.Month;

            await CloseModalAsync();
            NavManager.NavigateTo($"/admin/payroll-settlement/{empId}/{targetYear}/{targetMonth}");
        }

        // اجرای رویداد باز کردن کارنامه تفکیکی در صورت اتصال از صفحه والد
        protected async Task TriggerOpenReportCardAsync()
        {
            if (LoadedEmployee == null || !OnOpenReportCard.HasDelegate) return;
            var emp = LoadedEmployee;
            await CloseModalAsync();
            await OnOpenReportCard.InvokeAsync(emp);
        }
        // نگهداری کلید آخرین پروفایل بارگذاری‌شده جهت جلوگیری از واکشی تکراری
        private string _lastLoadedKey = string.Empty;

        // پایش تغییر پارامترهای ورودی و آغاز بارگذاری اطلاعات پروفایل
        protected override async Task OnParametersSetAsync()
        {
            if (!Show)
            {
                _lastLoadedKey = string.Empty;
                IsEditingHireDate = false;
                IsEditingCategory = false;
                return;
            }

            await LoadStoredLanguageAndCalendarAsync();
            if (CalendarManager != null)
            {
                CalendarManager.CurrentLanguage = CurrentLanguage;
            }

            string currentKey = $"{TargetType}_{TargetId}_{TargetUsername}";
            if (_lastLoadedKey == currentKey) return;

            _lastLoadedKey = currentKey;
            await LoadProfileDataAsync();
        }


        // واکشی ایزوله اطلاعات مدیر یا کارمند همراه با کنترل مجوز مشاهده و ثبت لاگ
        private async Task LoadProfileDataAsync()
        {
            IsLoading = true;
            ErrorMessage = string.Empty;
            LoadedEmployee = null;
            LoadedAdmin = null;
            RegisteredByAdminName = string.Empty;
            IsEditingBasicInfo = false;
            IsEditingHireDate = false;
            IsEditingCategory = false;
            BasicInfoEditError = string.Empty;
            HireDateEditError = string.Empty;
            EditFullName = string.Empty;
            EditPersonnelCode = string.Empty;
            EditPhone = string.Empty;

            try
            {
                var viewer = AdminState.CurrentOnlineAdmin;
                bool hasViewerAccess = viewer != null && (
                    viewer.IsSuperAdmin ||
                    viewer.CanAddEmployee ||
                    viewer.CanEditEmployee ||
                    viewer.CanDeleteEmployee ||
                    viewer.CanViewLocationMap ||
                    viewer.CanManageLocations
                );

                if (!hasViewerAccess)
                {
                    ErrorMessage = CalendarManager.Translate("PCal_Profile_NoViewPermission");
                    IsLoading = false;
                    return;
                }

                // حالت اول: بارگذاری پروفایل مدیر سیستم
                if (TargetType == "Admin")
                {
                    if (!viewer!.IsSuperAdmin && viewer.Id != TargetId && !string.Equals(viewer.Username, TargetUsername, StringComparison.OrdinalIgnoreCase))
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NoViewPermission");
                        IsLoading = false;
                        return;
                    }

                    LoadedAdmin = await AdminState.GetAdminProfileByIdOrUsernameAsync(TargetId, TargetUsername);
                    if (LoadedAdmin == null)
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NotFoundError");
                        IsLoading = false;
                        return;
                    }

                    if (LoadedAdmin.CreatedByAdminId.HasValue && LoadedAdmin.CreatedByAdminId.Value > 0)
                    {
                        var creatorAdmin = await AdminState.GetAdminProfileByIdOrUsernameAsync(LoadedAdmin.CreatedByAdminId.Value);
                        RegisteredByAdminName = creatorAdmin?.Username ?? $"Admin #{LoadedAdmin.CreatedByAdminId.Value}";
                    }
                    else
                    {
                        RegisteredByAdminName = CalendarManager.Translate("PCal_Profile_SystemInitialLabel");
                    }

                    await RecordProfileViewLogAsync(viewer, isTargetAdmin: true);
                }
                // حالت دوم: بارگذاری پروفایل کارمند
                else
                {
                    if (!TargetId.HasValue || TargetId.Value <= 0)
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NotFoundError");
                        IsLoading = false;
                        return;
                    }

                    LoadedEmployee = await PersonnelSvc.GetEmployeeByIdAsync(TargetId.Value);
                    if (LoadedEmployee == null)
                    {
                        ErrorMessage = CalendarManager.Translate("PCal_Profile_NotFoundError");
                        IsLoading = false;
                        return;
                    }

                    if (LoadedEmployee.CreatedByAdminId.HasValue && LoadedEmployee.CreatedByAdminId.Value > 0)
                    {
                        var creatorAdmin = await AdminState.GetAdminProfileByIdOrUsernameAsync(LoadedEmployee.CreatedByAdminId.Value);
                        RegisteredByAdminName = creatorAdmin?.Username ?? $"Admin #{LoadedEmployee.CreatedByAdminId.Value}";
                    }
                    else
                    {
                        RegisteredByAdminName = "-";
                    }

                    await RecordProfileViewLogAsync(viewer!, isTargetAdmin: false);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync(
                    sourceLocation: $"ProfileModal.LoadProfileDataAsync({TargetType}:{TargetId ?? 0}:{TargetUsername})",
                    ex: ex,
                    actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                    actorAdminUsername: AdminState.adminUsername,
                    targetEmp: LoadedEmployee,
                    currentLanguage: CurrentLanguage
                );

                ErrorMessage = $"⚠️ {ex.InnerException?.Message ?? ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        // ثبت رویداد مشاهده پروفایل مدیر یا کارمند در جدول تاریخچه اعلانات سرور
        private async Task RecordProfileViewLogAsync(AdminUser viewer, bool isTargetAdmin)
        {
            var now = DateTime.Now;
            string actorName = viewer.Username;
            string coloredActor = $"<span style='color: #dc3545; font-weight: 900;'>«{actorName}»</span>";
            var pCal = new PCalendar { CurrentLanguage = "fa" };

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

        // بستن مودال پروفایل و بازنشانی کامل وضعیت‌های ویرایش داخلی
        protected async Task CloseModalAsync()
        {
            Show = false;
            IsEditingBasicInfo = false;
            IsEditingHireDate = false;
            IsEditingCategory = false;
            BasicInfoEditError = string.Empty;
            HireDateEditError = string.Empty;
            _lastLoadedKey = string.Empty;
            await ShowChanged.InvokeAsync(false);
        }
    }
}
