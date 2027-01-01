using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;
using sqlite_web.Components.Models;
using sqlite_web.Services;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace sqlite_web.Components.Pages
{
    public partial class AdminPanel : AppBaseComponent, IDisposable
    {
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public GeoLocationService GeoService { get; set; } = default!;
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;
        [Inject] public Microsoft.JSInterop.IJSRuntime JSRuntime { get; set; } = default!;
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;
        // تزریق سرویس متمرکز ذخیره‌سازی تصاویر پرسنلی
        [Inject] public ImageStorageService ImageStorage { get; set; } = default!;
        // تزریق سرویس ناوبری جهت جابه‌جایی و هدایت مستقیم بین صفحات (مانند ورود سریع به ماهنامه پرسنل)
        [Inject] public NavigationManager NavigationManager { get; set; } = default!;

        // متغیرهای سلکتور سه‌تایی تاریخ شروع به کار (سال، ماه و روز) در فرم ثبت و ویرایش کارمند
        protected string empHireYear { get; set; } = string.Empty;
        protected string empHireMonth { get; set; } = string.Empty;
        protected string empHireDay { get; set; } = string.Empty;
        protected string empHireDateError { get; set; } = string.Empty;

        // نگهداری نام فیلدی که دچار خطای اعتبارسنجی شده است ("Name", "Code", "Phone")
        protected string EmpErrorField { get; set; } = string.Empty;
        // ثبت نام فیلد دارای خطا و فوکوس خودکار روی المنت HTML مربوطه
        private async Task SetEmpValidationErrorAsync(string fieldName, string elementId, string messageKey)
        {
            EmpErrorField = fieldName;

            // صدور اعلان خطای اعتبارسنجی فرم با زیردسته Validation و ثبت در سرور
            TriggerToast(
                category: "AdminPanel",
                subCategory: "Validation",
                messageKey: messageKey,
                isError: true
            );

            await InvokeAsync(StateHasChanged);

            try
            {
                await JSRuntime.InvokeVoidAsync("eval", $"setTimeout(function() {{ var el = document.getElementById('{elementId}'); if(el) {{ el.focus(); el.select(); }} }}, 50);");
            }
            catch { }
        }

        protected bool canAddPerm => AdminState.isCurrentUserSuperAdmin || (AdminState.CurrentOnlineAdmin?.CanAddEmployee ?? false);
        protected bool canEditPerm => AdminState.isCurrentUserSuperAdmin || (AdminState.CurrentOnlineAdmin?.CanEditEmployee ?? false);
        protected bool canDeletePerm => AdminState.isCurrentUserSuperAdmin || (AdminState.CurrentOnlineAdmin?.CanDeleteEmployee ?? false);
        // بررسی مجوز مشاهده نقشه موقعیت مکانی ورود و خروج پرسنل در کارنامه
        protected bool canViewMapPerm => AdminState.isCurrentUserSuperAdmin || (AdminState.CurrentOnlineAdmin?.CanViewLocationMap ?? false);

        protected string SystemMessage { get; set; } = string.Empty;

        protected bool isAttEditMode { get; set; } = false;
        private int? _editingAttendanceId = null;
        protected string TotalMonthlyHours { get; set; } = "00:00";

        protected bool showSettingsModal { get; set; } = false;
        // کنترل وضعیت باز یا بسته بودن مودال مدیریت روزهای تعطیل خاص
        protected bool showSpecialHolidaysModal { get; set; } = false;

        protected string settingsStartTime { get; set; } = "07:00";
        protected string settingsEndTime { get; set; } = "17:30";
        protected List<string> selectedOffDays { get; set; } = new();

        protected string newEmpName { get; set; } = string.Empty;
        protected string newEmpCode { get; set; } = string.Empty;


        protected string newEmpPhone { get; set; } = string.Empty;
        protected bool newEmpHiddenFromKiosk { get; set; } = false;
        protected bool isEmpEditMode { get; set; } = false;
        private int? _editingEmployeeId = null;
        // نگهداری لیست کامل دسته‌بندی‌های سه‌سطحی و شناسه‌های انتخاب‌شده در فیلتر جدول پرسنل
        protected List<PersonnelCategory> allCategories { get; set; } = new();
        protected int FilterMainCatId { get; set; } = 0;
        protected int FilterSub1CatId { get; set; } = 0;
        protected int FilterSub2CatId { get; set; } = 0;

        // متغیرهای نگهداری دسته‌بندی سه‌سطحی انتخاب‌شده در فرم ثبت و ویرایش کارمند
        protected int newEmpMainCatId { get; set; } = 0;
        protected int newEmpSub1CatId { get; set; } = 0;
        protected int newEmpSub2CatId { get; set; } = 0;


        protected bool showModal { get; set; } = false;
        protected bool showManualAddModal { get; set; } = false;
        protected bool showDeleteModal { get; set; } = false;

        protected Employee? selectedEmployee { get; set; }
        protected DateTime manualDate { get; set; } = DateTime.Today;
        protected DateTime manualOutDate { get; set; } = DateTime.Today;
        protected string manualInTime { get; set; } = "07:00";
        protected string manualOutTime { get; set; } = "17:30";
        // نگهداری لیست تاریخ‌های تعطیل خاص و مقادیر سلکتور سه‌تایی سال، ماه و روز در فرم تنظیمات
        protected List<string> selectedSpecialHolidays { get; set; } = new();                    
        protected List<Employee> employees { get; set; } = new();
        protected string SearchQuery { get; set; } = string.Empty;

        // لیست فیلترشده پرسنل متصل به متد مشترک سرویس پرسنل (ترکیب دسته‌بندی سه‌سطحی و عبارت جستجو)
        protected IEnumerable<Employee> FilteredEmployees =>
            PersonnelSvc.FilterEmployees(employees, FilterMainCatId, FilterSub1CatId, FilterSub2CatId, SearchQuery);
        // شماره صفحه فعلی جدول پرسنل در حالت صفحه‌بندی ۲۰ تایی
        protected int EmpCurrentPage { get; set; } = 1;

        // وضعیت نمایش یکجای تمام پرسنل بدون صفحه‌بندی (true = نمایش همه، false = نمایش ۲۰ تایی)
        protected bool EmpShowAll { get; set; } = false;

        // معیار مرتب‌سازی جدول پرسنل: "Name" (حروف الفبا) یا "Date" (تاریخ شروع به کار)
        protected string EmpSortBy { get; set; } = "Name";

        // جهت مرتب‌سازی جدول پرسنل: true برای صعودی و false برای نزولی
        protected bool EmpSortAscending { get; set; } = true;

        // تولید لیست نهایی پرسنل پس از اعمال مرتب‌سازی صعودی/نزولی و برش صفحه‌بندی ۲۰ تایی
        protected IEnumerable<Employee> PagedEmployees
        {
            get
            {
                // دریافت لیست فیلترشده پرسنل یا کالکشن خالی در صورت null بودن
                var baseQuery = FilteredEmployees ?? Enumerable.Empty<Employee>();

                // مرتب‌سازی لیست بر اساس تاریخ شروع به کار یا حروف الفبا (صعودی یا نزولی)
                IEnumerable<Employee> sorted = EmpSortBy == "Date"
                    ? (EmpSortAscending ? baseQuery.OrderBy(e => e.HireDate) : baseQuery.OrderByDescending(e => e.HireDate))
                    : (EmpSortAscending ? baseQuery.OrderBy(e => e.FullName) : baseQuery.OrderByDescending(e => e.FullName));

                // بازگرداندن کل لیست در حالت نمایش همه، یا انتخاب ۲۰ رکورد مربوط به صفحه جاری
                return EmpShowAll ? sorted : sorted.Skip((EmpCurrentPage - 1) * 20).Take(20);
            }
        }

        // تغییر فیلتر کتگوری اصلی جدول پرسنل، بازنشانی فرزندان و ذخیره دائمی در حافظه مرورگر
        protected async Task OnFilterMainCatChanged(ChangeEventArgs e)
        {
            FilterMainCatId = int.TryParse(e.Value?.ToString(), out int id) ? id : 0;
            FilterSub1CatId = 0;
            FilterSub2CatId = 0;

            try
            {
                await LocalStorage.SetAsync("AdminPanelSelectedMainCatId", FilterMainCatId);
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("AdminPanel.SaveMainCategoryStorage", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }


        // تغییر فیلتر کتگوری فرزند اول جدول پرسنل و بازنشانی فرزند دوم
        protected void OnFilterSub1CatChanged(ChangeEventArgs e)
        {
            FilterSub1CatId = int.TryParse(e.Value?.ToString(), out int id) ? id : 0;
            FilterSub2CatId = 0;
        }
        protected List<Attendance> allAttendances { get; set; } = new();
        protected string SelectedMonthFilter { get; set; } = string.Empty;
        protected string TotalRegularHours { get; set; } = "00:00";
        protected string TotalOvertimeHours { get; set; } = "00:00";
        // نگهداری تعداد روزهای کاری مفید در بازه انتخاب‌شده
        protected int TotalWorkedDays { get; set; } = 0;
        protected int TotalExpectedMonthDays { get; set; } = 0;
        protected string TotalCombinedHours { get; set; } = "00:00";

        public List<MonthOption> AvailableMonths { get; set; } = new();
        protected int? ActiveMobileDropdownId { get; set; } = null;
        public bool showEmpFormModal { get; set; } = false;
        public string previewImageUrl { get; set; } = string.Empty;

        protected string deleteModalTitle { get; set; } = string.Empty;
        protected string targetDeleteName { get; set; } = string.Empty;
        protected string deleteTargetMessage { get; set; } = string.Empty;
        protected string deleteModalSubMessage { get; set; } = string.Empty;
        private int _targetIdToDelete = 0;
        private string _deleteType = string.Empty;
        // متغیرهای کنترل وضعیت و شناسه کارمند انتخاب‌شده جهت نمایش در ماژول پروفایل
        protected bool showEmpProfileModal { get; set; } = false;
        protected int? profileTargetEmpId { get; set; }

        // باز کردن پنجره پروفایل جامع برای کارمند انتخاب‌شده با کلیک روی نام یا عکس او
        protected void OpenEmployeeProfileModal(int employeeId)
        {
            profileTargetEmpId = employeeId;
            showEmpProfileModal = true;
        }

        public class MonthOption
        {
            public string Value { get; set; } = string.Empty;
            public string Text { get; set; } = string.Empty;
        }
        // باز کردن مودال روزهای تعطیل خاص همراه با اطمینان از بارگذاری آخرین لیست ذخیره‌شده از تنظیمات سرور
        protected void OpenSpecialHolidaysModal()
        {
            if (selectedSpecialHolidays == null || !selectedSpecialHolidays.Any())
            {
                selectedSpecialHolidays = (AdminState.CurrentSettings?.SpecialHolidays ?? string.Empty)
                    .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(d => d.Trim())
                    .ToList();
            }
            showSpecialHolidaysModal = true;
        }
        // پرچم کنترل وضعیت باز یا بسته بودن مودال نقشه موقعیت جغرافیایی تردد در کارنامه
        protected bool showAttMapModal { get; set; } = false;

        // نگهداری رکورد تردد انتخاب‌شده جهت نمایش موقعیت ورود و خروج آن روی نقشه
        protected Attendance? mapTargetAttendance { get; set; }

        // بررسی اینکه آیا برای رکورد تردد حداقل یکی از مختصات ورود یا خروج ثبت شده است یا خیر
        protected bool HasValidCoordinates(Attendance att)
        {
            return !string.IsNullOrWhiteSpace(att.ClockInLocation) || !string.IsNullOrWhiteSpace(att.ClockOutLocation);
        }

        // تجزیه رشته مختصات جغرافیایی با فرمت "عرض,طول" به دو عدد اعشاری استاندارد برای ارسال به ماژول نقشه
        protected (double? lat, double? lng) ParseCoordPair(string? coord)
        {
            // در صورت خالی بودن رشته مختصات، مقادیر تهی برگردانده می‌شود
            if (string.IsNullOrWhiteSpace(coord)) return (null, null);

            // جداسازی عرض و طول جغرافیایی با جداکننده کاما
            var parts = coord.Split(',');

            // اعتبارسنجی دو بخشی بودن مختصات و تبدیل امن آن‌ها به عدد اعشاری با استاندارد انگلیسی
            if (parts.Length == 2 &&
                double.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double lat) &&
                double.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double lng))
            {
                return (lat, lng);
            }

            return (null, null);
        }

        // باز کردن مودال نقشه تعاملی برای نمایش نقاط ثبت ورود و خروج رکورد تردد انتخاب‌شده
        protected void OpenAttendanceMapModal(Attendance att)
        {
            // ثبت رکورد تردد هدف و فعال‌سازی نمایش مودال نقشه
            mapTargetAttendance = att;
            showAttMapModal = true;
        }

        // بستن مودال نقشه تعاملی و پاکسازی رکورد انتخاب‌شده از حافظه
        protected void CloseAttendanceMapModal()
        {
            // غیرفعال کردن نمایش مودال و آزادسازی مرجع رکورد تردد
            showAttMapModal = false;
            mapTargetAttendance = null;
        }

        protected override async Task OnInitializedAsync()
        {
            // اتصال صفحه به رویداد تغییر وضعیت مرکزی برای همگام‌سازی لحظه‌ای زبان
            AdminState.OnChange += HandleStateChanged;

            try
            {
                await AdminState.CheckAccessAndRedirectAsync();
                if (AdminState.IsAuthorized)
                {
                    await AdminState.LoadWorkSettingsAsync();
                    if (AdminState.CurrentSettings == null)
                    {
                        AdminState.CurrentSettings = new sqlite_web.Components.Models.Admin.WorkSettings
                        {
                            RegularStartTime = "07:00",
                            RegularEndTime = "17:30",
                            OffDaysOfWeek = "Saturday,Sunday",
                            DeficitThresholdMinutes = 15
                        };
                    }
                    await RefreshDataAsync();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in OnInitializedAsync: {ex.Message}");
            }
        }
        // استخراج نام کاربری ادمین ثبت‌کننده یا آخرین ویرایش‌کننده رکورد تردد برای نمایش در کارنامه
        protected string GetAttendanceAdminInfo(Attendance att)
        {
            // اولویت دادن به شناسه آخرین ادمین ویرایش‌کننده و در غیر این صورت استفاده از شناسه ادمین ثبت‌کننده اولیه
            int? targetAdminId = att.LastModifiedByAdminId ?? att.CreatedByAdminId;
            if (!targetAdminId.HasValue || targetAdminId.Value <= 0)
                return string.Empty;

            // جستجوی نام کاربری ادمین در لیست مدیران بارگذاری‌شده از سرور
            var admin = AdminState.AdminList?.FirstOrDefault(a => a.Id == targetAdminId.Value);
            if (admin != null && !string.IsNullOrWhiteSpace(admin.Username))
                return admin.Username;

            // بررسی تطابق شناسه با ادمین آنلاین فعلی در صورت به‌روز نبودن لیست مدیران
            if (AdminState.CurrentOnlineAdmin != null && AdminState.CurrentOnlineAdmin.Id == targetAdminId.Value)
                return AdminState.CurrentOnlineAdmin.Username;

            // نمایش شناسه عددی مدیر به عنوان مقدار پشتیبان در صورت حذف شدن حساب مدیر از دیتابیس
            return $"Admin #{targetAdminId.Value}";
        }


        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                // همگام‌سازی تنظیمات زبان و نوع تقویم ذخیره‌شده در مرورگر
                await SyncLanguageFromStorageAsync();

                // نمایش کارت شیشه‌ای اعلان خوش‌آمدگویی در صورت انتقال تازه از صفحه لاگین
                if (!string.IsNullOrWhiteSpace(AdminState.PendingLoginWelcomeUsername))
                {
                    string welcomeUser = AdminState.PendingLoginWelcomeUsername;
                    AdminState.PendingLoginWelcomeUsername = null;

                    string coloredAdmin = $"<span style='color: #0d6efd; font-weight: 900;'>«{welcomeUser}»</span>";
                    TriggerToast(
                        category: "Security",
                        subCategory: "LoginSuccess",
                        messageKey: "PCal_Login_SuccessFeedback",
                        args: new object[] { coloredAdmin },
                        isError: false
                    );

                    // جلوگیری از ثبت تکراری در دیتابیس چون لاگ ورود موفق قبلاً در AdminStateService ثبت شده است
                    if (ActiveToastList.Any())
                    {
                        ActiveToastList[0].IsSavedToDb = true;
                    }

                    await InvokeAsync(StateHasChanged);
                }

                // بازیابی دسته اصلی انتخاب‌شده قبلی در فیلتر پنل پرسنل از حافظه مرورگر
                try
                {
                    var savedAdminMainCat = await LocalStorage.GetAsync<int>("AdminPanelSelectedMainCatId");
                    if (savedAdminMainCat.Success && savedAdminMainCat.Value > 0 && allCategories.Any(c => c.Level == 1 && c.Id == savedAdminMainCat.Value))
                    {
                        FilterMainCatId = savedAdminMainCat.Value;
                        await InvokeAsync(StateHasChanged);
                    }
                }
                catch (Exception ex)
                {
                    // ثبت خطای احتمالی خواندن دسته اصلی از حافظه مرورگر در سرور
                    await ErrorLogger.LogBackendErrorAsync("AdminPanel.LoadMainCategoryStorage", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
                }
            }
        }



        // متد اختصاصی برای خواندن زبان از حافظه مرورگر و اعمال اجباری روی مترجم صفحه
        private async Task SyncLanguageFromStorageAsync()
        {
            try
            {
                await LoadStoredLanguageAndCalendarAsync();

                if (CalendarManager != null && !string.IsNullOrEmpty(CurrentLanguage))
                {
                    CalendarManager.CurrentLanguage = CurrentLanguage;
                }

                if (selectedEmployee != null)
                {
                    LoadAvailableMonths(selectedEmployee.Id);
                    CalculateFilteredHours(selectedEmployee.Id);
                }
            }
            catch { }

            await InvokeAsync(StateHasChanged);
        }

        // واکنش لحظه‌ای به تغییر زبان از هدر یا بخش تنظیمات
        private async void HandleStateChanged()
        {
            await SyncLanguageFromStorageAsync();
        }

        // آزادسازی رویداد هنگام خروج از صفحه
        public void Dispose()
        {
            AdminState.OnChange -= HandleStateChanged;
        }
        protected async Task SetSystemLanguage(string lang)
        {
            CurrentLanguage = lang;
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            CalendarManager.CurrentLanguage = lang;

            try { await LocalStorage.SetAsync("SystemLanguageSetting", lang); } catch { }

            // اطلاع‌رسانی آنی به هدر سایت (MainLayout) جهت تغییر هم‌زمان زبان دکمه‌های نوار بالا
            AdminState?.RefreshUIState();

            if (selectedEmployee != null)
            {
                LoadAvailableMonths(selectedEmployee.Id);
                CalculateFilteredHours(selectedEmployee.Id);
            }
            await InvokeAsync(StateHasChanged);
        }

        // تنظیم نوع تقویم سیستم (شمسی، میلادی یا هجری قمری) و ذخیره ماندگار در حافظه مرورگر
        protected async Task SetCalendarType(string calendarType)
        {
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            CalendarManager.CalendarType = calendarType;

            try { await LocalStorage.SetAsync("SystemCalendarTypeSetting", calendarType); } catch { }

            if (selectedEmployee != null)
            {
                LoadAvailableMonths(selectedEmployee.Id);
                CalculateFilteredHours(selectedEmployee.Id);
            }
            await InvokeAsync(StateHasChanged);
        }
      
        // باز کردن مودال ثبت کارمند جدید همراه با مقداردهی پیش‌فرض تاریخ شروع به کار به تاریخ روز جاری
        public void OpenAddEmployeeModal()
        {
            CloseAllMobileDropdowns();
            CancelEmpEdit();

            // پاکسازی پیام خطا و تنظیم تاریخ شروع به کار روی امروز در تقویم فعال
            empHireDateError = string.Empty;
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            CalendarManager.SyncFormCalendarFields(DateTime.Today, DateTime.Today);
            empHireYear = CalendarManager.ManualInYear ?? string.Empty;
            empHireMonth = CalendarManager.ManualInMonth ?? string.Empty;
            empHireDay = CalendarManager.ManualInDay ?? string.Empty;

            showEmpFormModal = true;
        }

        public void CloseEmpFormModal()
        {
            showEmpFormModal = false;
            CancelEmpEdit();
        }

        protected void OpenManualAddModal()
        {
            CancelAttEdit();
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            CalendarManager.SyncFormCalendarFields(DateTime.Today, DateTime.Today);
            CalendarManager.AttendanceValidationMessage = string.Empty;
            showManualAddModal = true;
        }

        protected void CloseManualAddModal()
        {
            showManualAddModal = false;
            CancelAttEdit();
        }

        protected void ToggleMobileMenuDropdown(int employeeId)
        {
            if (ActiveMobileDropdownId == employeeId) ActiveMobileDropdownId = null;
            else ActiveMobileDropdownId = employeeId;
        }

        protected void CloseAllMobileDropdowns() => ActiveMobileDropdownId = null;

        // آپلود، اعتبارسنجی فرمت و فشرده‌سازی تصویر پرسنل از طریق سرویس متمرکز ImageStorageService
        public async Task HandleImageUpload(InputFileChangeEventArgs e)
        {
            var result = await ImageStorage.SaveCompressedImageAsync(
                file: e.File,
                subFolder: "employees",
                filePrefix: "emp",
                previousImageUrl: previewImageUrl,
                currentLanguage: CurrentLanguage,
                actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                actorAdminUsername: AdminState.adminUsername
            );

            if (result.Success)
            {
                previewImageUrl = result.ImageUrl;
            }
            else if (!string.IsNullOrEmpty(result.ErrorKey))
            {
                TriggerToast(
                    category: "AdminPanel",
                    subCategory: "Validation",
                    messageKey: result.ErrorKey,
                    isError: true
                );
            }
        }



        // اعتبارسنجی مجزای فیلدها و ذخیره یا ویرایش اطلاعات کارمند از طریق سرویس پرسنل همراه با ثبت اعلان‌ها
        protected async Task SaveEmployeeData()
        {
            // پاکسازی وضعیت خطای قبلی از روی تمام فیلدهای فرم پیش از بررسی مجدد
            EmpErrorField = string.Empty;

            // بررسی پر بودن فیلد اجباری نام و فوکوس روی آن در صورت خالی بودن
            if (string.IsNullOrWhiteSpace(newEmpName))
            {
                await SetEmpValidationErrorAsync("Name", "empNameInput", "PCal_AdminPanel_EmpNameRequired");
                return;
            }

            // بررسی پر بودن فیلد اجباری کد ملی و فوکوس روی آن در صورت خالی بودن
            if (string.IsNullOrWhiteSpace(newEmpCode))
            {
                await SetEmpValidationErrorAsync("Code", "empCodeInput", "PCal_AdminPanel_EmpCodeRequired");
                return;
            }

            // کنترل سقف مجاز ۴۰ کاراکتر برای نام و نام خانوادگی همراه با قرمز کردن کادر
            if (newEmpName.Length > 40)
            {
                await SetEmpValidationErrorAsync("Name", "empNameInput", "PCal_AdminPanel_ErrNameLength");
                return;
            }

            // کنترل بازه مجاز طول کد ملی (حداقل ۱۰ و حداکثر ۲۰ رقم) همراه با فوکوس
            if (newEmpCode.Length < 10 || newEmpCode.Length > 20)
            {
                await SetEmpValidationErrorAsync("Code", "empCodeInput", "PCal_AdminPanel_ErrCodeLength");
                return;
            }

            // کنترل سقف مجاز ۱۵ رقم برای شماره تماس در صورت وارد شدن همراه با فوکوس
            if (!string.IsNullOrWhiteSpace(newEmpPhone) && newEmpPhone.Length > 15)
            {
                await SetEmpValidationErrorAsync("Phone", "empPhoneInput", "PCal_AdminPanel_ErrPhoneLength");
                return;
            }

            try
            {
                // بررسی سطح دسترسی مدیر متناسب با حالت ویرایش یا افزودن پرسنل جدید
                if (isEmpEditMode && _editingEmployeeId.HasValue)
                {
                    if (!canEditPerm && !AdminState.isCurrentUserSuperAdmin) return;
                }
                else
                {
                    if (!canAddPerm && !AdminState.isCurrentUserSuperAdmin) return;
                }

                // بررسی تکراری نبودن کد ملی در دیتابیس از طریق سرویس پرسنل
                int? excludeId = isEmpEditMode ? _editingEmployeeId : null;
                bool isCodeDuplicate = await PersonnelSvc.IsPersonnelCodeDuplicateAsync(newEmpCode, excludeId);
                if (isCodeDuplicate)
                {
                    string dupKey = isEmpEditMode ? "PCal_AdminPanel_DuplicateCodeEdit" : "PCal_AdminPanel_DuplicateCodeAdd";
                    await SetEmpValidationErrorAsync("Code", "empCodeInput", dupKey);
                    return;
                }
                // محاسبه و کنترل اعتبار تاریخ شروع به کار نسبت به اولین حضور ثبت‌شده کارمند
                empHireDateError = string.Empty;
                DateTime selectedHireDate = CalendarManager.ParseFormFieldsToDateTime(empHireYear, empHireMonth, empHireDay, "12:00").Date;

                if (isEmpEditMode && _editingEmployeeId.HasValue)
                {
                    DateTime? earliestAttDate = await PersonnelSvc.GetEarliestAttendanceDateAsync(_editingEmployeeId.Value);
                    if (earliestAttDate.HasValue && selectedHireDate > earliestAttDate.Value.Date)
                    {
                        string formattedFirstAtt = CalendarManager.GetDynamicFormattedDate(earliestAttDate.Value);
                        empHireDateError = string.Format(CalendarManager.Translate("PCal_Emp_HireDateAfterAttendanceErr"), formattedFirstAtt);
                        return;
                    }
                }

                // ارسال اطلاعات فرم به سرویس پرسنل جهت ثبت رکورد جدید یا به‌روزرسانی پرونده موجود به صورت ایزوله
                var result = await PersonnelSvc.SaveOrUpdateEmployeeAsync(
                    editingId: excludeId,
                    fullName: newEmpName,
                    phone: newEmpPhone,
                    personnelCode: newEmpCode,
                    imagePath: previewImageUrl,
                    isHiddenFromKiosk: newEmpHiddenFromKiosk,
                    mainCatId: newEmpMainCatId > 0 ? newEmpMainCatId : null,
                    sub1CatId: newEmpSub1CatId > 0 ? newEmpSub1CatId : null,
                    sub2CatId: newEmpSub2CatId > 0 ? newEmpSub2CatId : null,
                    actorAdminId : AdminState.CurrentOnlineAdmin?.Id,
                    hireDate: selectedHireDate
                );

                // در صورت انجام موفق عملیات در سرویس، اعلان مناسب صادر می‌شود
                if (result.SavedEmployee != null)
                {
                    string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{newEmpName}»</span>";

                    if (isEmpEditMode)
                    {
                        // بررسی تغییر وضعیت پنهان‌سازی کارمند در کیوسک جهت صدور لاگ اختصاصی
                        if (result.VisibilityChanged)
                        {
                            string visibilityKey = newEmpHiddenFromKiosk
                                ? "PCal_AdminPanel_EmpHiddenFromKioskLog"
                                : "PCal_AdminPanel_EmpShownInKioskLog";

                            TriggerToast(
                                category: "AdminPanel",
                                subCategory: "KioskVisibility",
                                messageKey: visibilityKey,
                                args: new object[] { coloredEmpName },
                                isError: false,
                                targetEmp: result.SavedEmployee
                            );
                        }
                        else
                        {
                            TriggerToast(
                                category: "AdminPanel",
                                subCategory: "EmployeeInfo",
                                messageKey: "PCal_AdminPanel_EmpEditSuccess",
                                args: new object[] { coloredEmpName },
                                isError: false,
                                targetEmp: result.SavedEmployee
                            );
                        }
                    }
                    else
                    {
                        TriggerToast(
                            category: "AdminPanel",
                            subCategory: "EmployeeInfo",
                            messageKey: "PCal_AdminPanel_EmpAddSuccess",
                            args: new object[] { coloredEmpName },
                            isError: false,
                            targetEmp: result.SavedEmployee
                        );
                    }
                }

                // بارگذاری مجدد لیست پرسنل در جدول صفحه و بستن مودال فرم
                await RefreshDataAsync();
                CloseEmpFormModal();
            }
            catch (Exception ex)
            {
                // ثبت جزئیات فنی خطای رخ‌داده در تاریخچه اعلانات سرور جهت بررسی سوپر ادمین
                await ErrorLogger.LogBackendErrorAsync("AdminPanel.SaveEmployeeData", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // واکشی اطلاعات پرسنل، دسته‌بندی‌ها و سوابق تردد متناسب با محدوده شعبه مدیر آنلاین
        private async Task RefreshDataAsync()
        {
            try
            {
                // استخراج شناسه شعبه اختصاصی مدیر در صورت محدود بودن حساب به یک دسته اصلی
                int? branchId = AdminState.CurrentAdminBranchId;

                // بارگذاری فهرست پرسنل و دسته‌بندی‌های مجاز در محدوده دسترسی مدیر
                employees = await PersonnelSvc.GetEmployeesAsync(onlyVisibleInKiosk: false, restrictedMainCategoryId: branchId);
                allAttendances = await PersonnelSvc.GetAllAttendancesAsync();
                allCategories = await PersonnelSvc.GetAllCategoriesAsync(branchId);
                await AdminState.LoadAdminsDataAsync();

                // بازمحاسبه آمار کارکرد کارمند انتخاب‌شده با تقویم رسمی شعبه او
                if (selectedEmployee != null && selectedEmployee.Id > 0)
                {
                    if (CalendarManager != null)
                        CalendarManager.CalendarType = PersonnelSvc.GetEmployeeOfficialCalendarType(selectedEmployee, allCategories);

                    LoadAvailableMonths(selectedEmployee.Id);
                    CalculateFilteredHours(selectedEmployee.Id);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("AdminPanel.RefreshDataAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // باز کردن پنجره کارنامه تفکیکی و همگام‌سازی تقویم با تقویم رسمی دسته اصلی کارمند
        protected void OpenReportModal(Employee emp)
        {
            selectedEmployee = emp;
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            CalendarManager.CalendarType = PersonnelSvc.GetEmployeeOfficialCalendarType(emp, allCategories);
            SelectedMonthFilter = "ALL";
            showModal = true;
            LoadAvailableMonths(emp.Id);
            CalculateFilteredHours(emp.Id);
        }

        // مقداردهی اولیه فرم ویرایش کارمند همراه با تنظیم تقویم رسمی شعبه او برای تاریخ شروع همکاری
        protected void StartEmpEdit(Employee emp)
        {
            ActiveMobileDropdownId = null;
            selectedEmployee = emp;
            isEmpEditMode = true;
            _editingEmployeeId = emp.Id;

            // بارگذاری مشخصات هویتی و دسته‌بندی سه‌سطحی کارمند در فیلدهای فرم
            newEmpName = emp.FullName ?? string.Empty;
            newEmpCode = emp.PersonnelCode ?? string.Empty;
            newEmpPhone = emp.Phone ?? string.Empty;
            previewImageUrl = emp.ImagePath;
            newEmpHiddenFromKiosk = emp.IsHiddenFromKiosk;
            newEmpMainCatId = emp.MainCategoryId ?? 0;
            newEmpSub1CatId = emp.SubCategory1Id ?? 0;
            newEmpSub2CatId = emp.SubCategory2Id ?? 0;
            empHireDateError = string.Empty;

            // همگام‌سازی تاریخ شروع به کار با تقویم رسمی دسته اصلی کارمند
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            CalendarManager.CalendarType = PersonnelSvc.GetEmployeeOfficialCalendarType(emp, allCategories);
            DateTime initialHire = emp.HireDate.Year > 1900 ? emp.HireDate : DateTime.Today;
            CalendarManager.SyncFormCalendarFields(initialHire, initialHire);
            empHireYear = CalendarManager.ManualInYear ?? string.Empty;
            empHireMonth = CalendarManager.ManualInMonth ?? string.Empty;
            empHireDay = CalendarManager.ManualInDay ?? string.Empty;

            showEmpFormModal = true;
        }


        // بازنشانی و پاکسازی کامل متغیرهای فرم ثبت و ویرایش کارمند
        protected void CancelEmpEdit()
        {
            isEmpEditMode = false;
            _editingEmployeeId = null;
            newEmpName = string.Empty;
            newEmpPhone = string.Empty;
            newEmpCode = string.Empty;
            previewImageUrl = string.Empty;
            newEmpHiddenFromKiosk = false;
            newEmpMainCatId = 0;
            newEmpSub1CatId = 0;
            newEmpSub2CatId = 0;
            EmpErrorField = string.Empty;
        }

        protected void TriggerDeleteEmployee(int id, string name)
        {
            if (!canDeletePerm) return;
            _targetIdToDelete = id;
            _deleteType = "Employee";
            deleteModalTitle = CalendarManager.Translate("PCal_AdminPanel_DelEmpTitle");
            targetDeleteName = name;
            deleteTargetMessage = string.Format(CalendarManager.Translate("PCal_AdminPanel_DelEmpMsg"), name);
            deleteModalSubMessage = CalendarManager.Translate("PCal_AdminPanel_DelEmpSubMsg");
            ActiveMobileDropdownId = null;
            showDeleteModal = true;
        }
        // ثبت حضور فوری کارمند از طریق سرویس پرسنل در صورت داشتن مجوز ویرایش
        protected async Task ForcePresent(int empId)
        {
            // بررسی سطح دسترسی ادمین برای ویرایش تردد پرسنل
            if (!canEditPerm) return;

            // ثبت رکورد ورود جدید با منبع مدیریتی در دیتابیس از طریق سرویس پرسنل
            await PersonnelSvc.RecordClockInAsync(
                employeeId: empId,
                clockInTime: DateTime.Now,
                entrySource: "AdminFast",
                coordinates: null,
                locationName: null,
                adminId: AdminState.CurrentOnlineAdmin?.Id
            );

            // بارگذاری مجدد داده‌های جدول جهت نمایش وضعیت جدید کارمند
            await RefreshDataAsync();
        }

        // ثبت سریع ورود کارمند از جدول پرسنل از طریق سرویس پرسنل همراه با ثبت بی‌صدای مختصات جغرافیایی ادمین
        protected async Task StartAttendanceNow(int employeeId)
        {
            // کنترل مجوز ویرایش تردد ادمین آنلاین
            if (!canEditPerm) return;

            try
            {
                // دریافت شناسه، نام کاربری ادمین فعلی و زمان دقیق سرور
                int? currentAdminId = AdminState.CurrentOnlineAdmin?.Id;
                string currentAdminName = AdminState.CurrentOnlineAdmin?.Username ?? "Admin";
                var now = DateTime.Now;

                // دریافت مختصات جغرافیایی لحظه‌ای دستگاه ادمین از مرورگر
                var adminLoc = await GeoService.GetCurrentDeviceLocationAsync();

                // ارسال اطلاعات به سرویس پرسنل جهت ثبت ایزوله رکورد ورود سریع در دیتابیس
                var result = await PersonnelSvc.RecordClockInAsync(
                    employeeId: employeeId,
                    clockInTime: now,
                    entrySource: "AdminFast",
                    coordinates: adminLoc.FormattedCoordinates,
                    locationName: null,
                    adminId: currentAdminId
                );

                // در صورت وجود تردد باز قبلی برای کارمند، پیام هشدار نمایش داده می‌شود
                if (!result.Success)
                {
                    var existingEmp = employees.FirstOrDefault(e => e.Id == employeeId);
                    TriggerToast(
                        category: "AdminPanel",
                        subCategory: "QuickAttendance",
                        messageKey: "PCal_MainHome_AlreadyHasOpenRecord",
                        isError: true,
                        targetEmp: existingEmp
                    );
                    return;
                }

                // استخراج نام کارمند و قالب‌بندی رنگی آن جهت نمایش در بنر اعلان
                var targetEmp = employees.FirstOrDefault(e => e.Id == employeeId);
                string empName = targetEmp?.FullName ?? string.Empty;
                string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{empName}»</span>";

                // نمایش اعلان شیشه‌ای ساده ثبت ورود سریع به ادمین بدون افشای مختصات روی صفحه
                TriggerToast(
                    category: "AdminPanel",
                    subCategory: "QuickAttendance",
                    messageKey: "PCal_AdminPanel_FastInSuccess",
                    args: new object[] { coloredEmpName },
                    isError: false,
                    targetEmp: targetEmp,
                    eventDate: now.ToString("yyyy-MM-dd"),
                    eventTime: now.ToString("HH:mm:ss")
                );

                // ثبت بی‌صدای مختصات مکانی ادمین در تاریخچه اعلانات سرور با زیردسته AdminLocation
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

                // بارگذاری مجدد داده‌های جدول پرسنل
                await RefreshDataAsync();
            }
            catch (Exception ex)
            {
                // ثبت جزئیات فنی خطا در لاگر مرکزی و نمایش پیام خطای ساده در رابط کاربری
                await ErrorLogger.LogBackendErrorAsync("AdminPanel.StartAttendanceNow", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
                TriggerToast("AdminPanel", "QuickAttendance", "PCal_AdminPanel_FastInError", new object[] { ex.Message }, isError: true);
            }

            await InvokeAsync(StateHasChanged);
        }

        // ثبت سریع خروج کارمند از جدول پرسنل از طریق سرویس پرسنل همراه با ثبت بی‌صدای مختصات جغرافیایی ادمین
        protected async Task StopAttendanceNow(int attendanceId)
        {
            // کنترل مجوز ویرایش تردد ادمین آنلاین
            if (!canEditPerm) return;

            try
            {
                // دریافت شناسه، نام کاربری ادمین فعلی و زمان دقیق سرور
                int? currentAdminId = AdminState.CurrentOnlineAdmin?.Id;
                string currentAdminName = AdminState.CurrentOnlineAdmin?.Username ?? "Admin";
                var now = DateTime.Now;

                // دریافت مختصات جغرافیایی لحظه‌ای دستگاه ادمین از مرورگر
                var adminLoc = await GeoService.GetCurrentDeviceLocationAsync();

                // ارسال دستور ثبت خروج به سرویس پرسنل جهت به‌روزرسانی ایزوله رکورد تردد باز
                var updatedAttendance = await PersonnelSvc.RecordClockOutAsync(
                    attendanceId: attendanceId,
                    clockOutTime: now,
                    coordinates: adminLoc.FormattedCoordinates,
                    adminId: currentAdminId
                );

                // در صورت یافتن و به‌روزرسانی موفق رکورد تردد، اعلان‌ها صادر می‌شوند
                if (updatedAttendance != null)
                {
                    var targetEmp = employees.FirstOrDefault(e => e.Id == updatedAttendance.EmployeeId);
                    string empName = targetEmp?.FullName ?? string.Empty;
                    string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{empName}»</span>";

                    // نمایش اعلان شیشه‌ای ساده ثبت خروج سریع به ادمین بدون افشای مختصات روی صفحه
                    TriggerToast(
                        category: "AdminPanel",
                        subCategory: "QuickAttendance",
                        messageKey: "PCal_AdminPanel_FastOutSuccess",
                        args: new object[] { coloredEmpName },
                        isError: false,
                        targetEmp: targetEmp,
                        eventDate: now.ToString("yyyy-MM-dd"),
                        eventTime: now.ToString("HH:mm:ss")
                    );

                    // ثبت بی‌صدای مختصات مکانی ادمین در تاریخچه اعلانات سرور با زیردسته AdminLocation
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

                    // بارگذاری مجدد داده‌های جدول پرسنل
                    await RefreshDataAsync();
                }
            }
            catch (Exception ex)
            {
                // ثبت جزئیات فنی خطا در لاگر مرکزی و نمایش پیام خطای ساده در رابط کاربری
                await ErrorLogger.LogBackendErrorAsync("AdminPanel.StopAttendanceNow", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
                TriggerToast("AdminPanel", "QuickAttendance", "PCal_AdminPanel_FastOutError", new object[] { ex.Message }, isError: true);
            }

            await InvokeAsync(StateHasChanged);
        }

        // ثبت دستی یا ویرایش ساعت کاری پرسنل از طریق سرویس پرسنل همراه با ذخیره تاریخچه تغییرات ادمین
        protected async Task AddManualAttendance()
        {
            // بررسی سطح دسترسی مدیر و انتخاب شدن کارمند هدف
            if (!canEditPerm) return;
            if (selectedEmployee == null) return;

            // اطمینان از مقداردهی اولیه شیء مدیریت تقویم
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();

            try
            {
                // تبدیل فیلدهای سال، ماه و روز انتخاب شده در فرم به تاریخ استاندارد میلادی
                manualDate = CalendarManager.ParseFormFieldsToDateTime(CalendarManager.ManualInYear, CalendarManager.ManualInMonth, CalendarManager.ManualInDay, "00:00");
                manualOutDate = CalendarManager.ParseFormFieldsToDateTime(CalendarManager.ManualOutYear, CalendarManager.ManualOutMonth, CalendarManager.ManualOutDay, "00:00");

                // ترکیب تاریخ و ساعت وارد شده برای ایجاد زمان دقیق ورود و خروج
                var inTime = DateTime.Parse($"{manualDate:yyyy-MM-dd} {manualInTime}");
                var outTime = DateTime.Parse($"{manualOutDate:yyyy-MM-dd} {manualOutTime}");

                // ۱. بررسی یکسان بودن تاریخ روز ورود و روز خروج
                if (inTime.Date != outTime.Date)
                {
                    CalendarManager.AttendanceValidationMessage = CalendarManager.Translate("PCal_AdminPanel_ManualDateMismatch");

                    // ثبت خطای عدم تطابق تاریخ در تاریخچه اعلان‌های سرور با زیردسته ReportCard
                    TriggerToast(
                        category: "AdminPanel",
                        subCategory: "ReportCard",
                        messageKey: "PCal_AdminPanel_ManualDateMismatch",
                        isError: true,
                        targetEmp: selectedEmployee
                    );
                    return;
                }

                // ۲. جلوگیری از ثبت ساعت خروج زودتر از ساعت ورود
                if (outTime < inTime)
                {
                    CalendarManager.AttendanceValidationMessage = CalendarManager.Translate("PCal_AdminPanel_ManualTimeOrderError");

                    // ثبت خطای ترتیب ساعت در تاریخچه اعلان‌های سرور با زیردسته ReportCard
                    TriggerToast(
                        category: "AdminPanel",
                        subCategory: "ReportCard",
                        messageKey: "PCal_AdminPanel_ManualTimeOrderError",
                        isError: true,
                        targetEmp: selectedEmployee
                    );
                    return;
                }

                // دریافت مشخصات ادمین آنلاین جهت ثبت در تاریخچه و لاگ سیستم
                int? currentAdminId = AdminState.CurrentOnlineAdmin?.Id;
                string currentAdminName = AdminState.CurrentOnlineAdmin?.Username ?? "Admin";

                // ارسال اطلاعات به سرویس پرسنل جهت ثبت یا ویرایش ایزوله تردد همراه با لاگ ممیزی
                int? editId = isAttEditMode ? _editingAttendanceId : null;
                bool saved = await PersonnelSvc.SaveOrUpdateManualAttendanceAsync(
                    editingAttendanceId: editId,
                    employeeId: selectedEmployee.Id,
                    inTime: inTime,
                    outTime: outTime,
                    adminId: currentAdminId,
                    auditReason: CalendarManager.Translate("PCal_AdminPanel_AuditEditReason")
                );

                if (saved)
                {
                    // قالب‌بندی نام کارمند با رنگ قرمز و انتخاب کلید ترجمه مناسب برای ویرایش یا افزودن
                    string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{selectedEmployee.FullName}»</span>";
                    string msgKey = isAttEditMode ? "PCal_AdminPanel_ManualEditSuccess" : "PCal_AdminPanel_ManualAddSuccess";

                    // صدور اعلان شیشه‌ای چندزبانه و ثبت در تاریخچه سوپر ادمین با زیردسته ReportCard و زمان رویداد
                    TriggerToast(
                        category: "AdminPanel",
                        subCategory: "ReportCard",
                        messageKey: msgKey,
                        args: new object[] { coloredEmpName },
                        isError: false,
                        targetEmp: selectedEmployee,
                        eventDate: inTime.ToString("yyyy-MM-dd"),
                        eventTime: $"{inTime:HH:mm} - {outTime:HH:mm}"
                    );
                }

                // بستن مودال ثبت دستی، بازمحاسبه ساعات کارنامه و بازنشانی فرم
                showManualAddModal = false;
                await RefreshDataAsync();
                CalculateFilteredHours(selectedEmployee.Id);
                CancelAttEdit();
            }
            catch
            {
                // ۳. نمایش خطا در صورت نامعتبر بودن فرمت ساعت تایپ شده
                CalendarManager.AttendanceValidationMessage = CalendarManager.Translate("PCal_AdminPanel_InvalidTimeFormat");

                // ثبت خطای فرمت زمان در تاریخچه اعلان‌های سرور با زیردسته ReportCard
                TriggerToast(
                    category: "AdminPanel",
                    subCategory: "ReportCard",
                    messageKey: "PCal_AdminPanel_InvalidTimeFormat",
                    isError: true,
                    targetEmp: selectedEmployee
                );
            }
        }

        protected void CloseModal() { showModal = false; selectedEmployee = null; }
        protected void ClearSystemMessage() => SystemMessage = string.Empty;

        protected string GetSingleDuration(Attendance att)
        {
            if (att.ClockInTime == null || att.ClockOutTime == null)
                return CalendarManager.Translate("PCal_AdminPanel_ActiveAttendance");

            var diff = att.ClockOutTime.Value - att.ClockInTime.Value;
            return $"{(int)diff.TotalHours:00}:{diff.Minutes:00}";
        }

        protected void StartAttEdit(Attendance att)
        {
            isAttEditMode = true;
            _editingAttendanceId = att.Id;
            manualInTime = att.ClockInTime.HasValue ? att.ClockInTime.Value.ToString("HH:mm") : "07:00";
            manualOutTime = att.ClockOutTime.HasValue ? att.ClockOutTime.Value.ToString("HH:mm") : "17:30";

            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();

            CalendarManager.SyncFormCalendarFields(att.ClockInTime ?? DateTime.Today, att.ClockOutTime ?? DateTime.Today);
            CalendarManager.AttendanceValidationMessage = string.Empty;

            showManualAddModal = true;
        }

        protected void CancelAttEdit()
        {
            isAttEditMode = false;
            _editingAttendanceId = null;
            manualInTime = "07:00";
            manualOutTime = "17:30";

            if (CalendarManager != null)
            {
                CalendarManager.SyncFormCalendarFields(DateTime.Today, DateTime.Today);
                CalendarManager.AttendanceValidationMessage = string.Empty;
            }
        }

        // واکشی لیست ماه‌های دارای سابقه تردد برای پرسنل انتخاب‌شده بر اساس نوع تقویم فعال (شمسی، قمری یا میلادی)
        private void LoadAvailableMonths(int employeeId)
        {
            AvailableMonths.Clear();

            // افزودن گزینه پیش‌فرض نمایش تمامی ماه‌ها در ابتدای لیست
            AvailableMonths.Add(new MonthOption
            {
                Value = "ALL",
                Text = CalendarManager.Translate("PCal_AdminPanel_AllMonths")
            });

            // فیلتر کردن رکوردهای تردد دارای تاریخ ورود معتبر برای کارمند انتخاب‌شده
            var allRecords = allAttendances
                .Where(a => a.EmployeeId == employeeId && a.ClockInTime.HasValue).ToList();

            // استخراج سال و ماه یکتا بر اساس تقویم هجری شمسی
            if (CalendarManager.CalendarType == "Persian")
            {
                System.Globalization.PersianCalendar pc = new System.Globalization.PersianCalendar();
                var pDates = allRecords.Select(a => new
                {
                    Year = pc.GetYear(a.ClockInTime!.Value),
                    Month = pc.GetMonth(a.ClockInTime!.Value)
                }).Distinct().OrderByDescending(d => d.Year).ThenByDescending(d => d.Month).ToList();

                foreach (var d in pDates)
                {
                    string monthText = CalendarManager.GetDynamicMonthText(d.Year, d.Month);
                    AvailableMonths.Add(new MonthOption { Value = $"{d.Year}-{d.Month}", Text = monthText });
                }
            }
            // استخراج سال و ماه یکتا بر اساس تقویم هجری قمری
            else if (CalendarManager.CalendarType == "Hijri")
            {
                System.Globalization.HijriCalendar hc = new System.Globalization.HijriCalendar();
                var hDates = allRecords.Select(a => new
                {
                    Year = hc.GetYear(a.ClockInTime!.Value),
                    Month = hc.GetMonth(a.ClockInTime!.Value)
                }).Distinct().OrderByDescending(d => d.Year).ThenByDescending(d => d.Month).ToList();

                foreach (var d in hDates)
                {
                    string monthText = CalendarManager.GetDynamicMonthText(d.Year, d.Month);
                    AvailableMonths.Add(new MonthOption { Value = $"{d.Year}-{d.Month}", Text = monthText });
                }
            }
            // استخراج سال و ماه یکتا بر اساس تقویم میلادی
            else
            {
                var mDates = allRecords.Select(a => new
                {
                    Year = a.ClockInTime!.Value.Year,
                    Month = a.ClockInTime!.Value.Month
                }).Distinct().OrderByDescending(d => d.Year).ThenByDescending(d => d.Month).ToList();

                foreach (var d in mDates)
                {
                    string monthText = CalendarManager.GetDynamicMonthText(d.Year, d.Month);
                    AvailableMonths.Add(new MonthOption { Value = $"{d.Year}-{d.Month}", Text = monthText });
                }
            }

            // تنظیم حالت پیش‌فرض روی نمایش همه ماه‌ها در صورت خالی بودن فیلتر
            if (string.IsNullOrEmpty(SelectedMonthFilter)) SelectedMonthFilter = "ALL";
        }

        protected void OnMonthSelectorChanged(ChangeEventArgs e)
        {
            SelectedMonthFilter = e.Value?.ToString() ?? string.Empty;
            if (selectedEmployee != null) CalculateFilteredHours(selectedEmployee.Id);
        }

        protected async Task HandleMobileActionChanged(string actionType, Employee emp, int activeAttendanceId)
        {
            if (string.IsNullOrEmpty(actionType)) return;
            switch (actionType)
            {
                case "REPORT":
                    OpenReportModal(emp);
                    CloseAllMobileDropdowns();
                    break;
                case "START_ATT":
                    if (canEditPerm) await ForcePresent(emp.Id);
                    break;
                case "STOP_ATT":
                    if (canEditPerm && activeAttendanceId > 0) await StopAttendanceNow(activeAttendanceId);
                    break;
                case "EDIT_EMP":
                    if (canEditPerm) { StartEmpEdit(emp); CloseAllMobileDropdowns(); }
                    break;
                case "DELETE_EMP":
                    if (canDeletePerm) { TriggerDeleteEmployee(emp.Id, emp.FullName); CloseAllMobileDropdowns(); }
                    break;
            }
            await InvokeAsync(StateHasChanged);
        }

  

        protected void TriggerDeleteTimeRecord(Attendance att)
        {
            if (att == null) return;
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();

            _targetIdToDelete = att.Id;
            _deleteType = "Attendance";
            deleteModalTitle = CalendarManager.Translate("PCal_AdminPanel_DelAttTitle");

            string dateStr = CalendarManager.GetDynamicFormattedDate(att.ClockInTime);
            string timeStr = att.ClockInTime.HasValue ? att.ClockInTime.Value.ToString("HH:mm") : "00:00";

            targetDeleteName = string.Format(CalendarManager.Translate("PCal_AdminPanel_DelAttTargetName"), dateStr, timeStr);
            deleteTargetMessage = string.Format(CalendarManager.Translate("PCal_AdminPanel_DelAttMsg"), dateStr);
            deleteModalSubMessage = CalendarManager.Translate("PCal_AdminPanel_DelAttSubMsg");
            showDeleteModal = true;
        }
        protected void CancelDeleteModal() => showDeleteModal = false;
        // اجرای عملیات حذف تایید شده (پرونده پرسنل یا رکورد تردد) همراه با راستی‌آزمایی مجوز حذف ادمین در سرویس و پاکسازی فایل تصویر
        // اجرای عملیات حذف تایید شده (پرونده پرسنل یا رکورد تردد) همراه با راستی‌آزمایی مجوز حذف ادمین در سرویس و پاکسازی فایل تصویر
        protected async Task ExecuteConfirmedDelete()
        {
            // بستن پنجره مودال تاییدیه حذف پیش از شروع تراکنش دیتابیس
            showDeleteModal = false;

            // بررسی معتبر بودن شناسه رکورد هدف برای حذف
            if (_targetIdToDelete <= 0) return;

            // دریافت شناسه ادمین آنلاین جهت تایید سطح دسترسی DeleteEmployee در کلاس پایه سرویس
            int? actorAdminId = AdminState.CurrentOnlineAdmin?.Id;

            try
            {
                // حالت اول: حذف کامل پرونده یک کارمند، کلیه ترددهای او و فایل تصویر پروفایل
                if (_deleteType == "Employee")
                {
                    // فراخوانی سرویس پرسنل جهت حذف ایزوله کارمند همراه با کنترل مجوز DeleteEmployee در دیتابیس
                    var deletedEmployee = await PersonnelSvc.DeleteEmployeeWithAttendancesAsync(_targetIdToDelete, actorAdminId);
                    if (deletedEmployee != null)
                    {
                        // پاکسازی فایل تصویر کارمند از پوشه wwwroot سرور جهت جلوگیری از انباشت فایل‌های بلااستفاده
                        ImageStorage.DeleteImageFile(deletedEmployee.ImagePath);

                        // قالب‌بندی نام کارمند با رنگ قرمز و فونت ضخیم جهت نمایش در بنر اعلان بالای صفحه
                        string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{deletedEmployee.FullName}»</span>";

                        // صدور اعلان شیشه‌ای چندزبانه و ثبت در تاریخچه سوپر ادمین با زیردسته EmployeeInfo
                        TriggerToast(
                            category: "AdminPanel",
                            subCategory: "EmployeeInfo",
                            messageKey: "PCal_AdminPanel_EmpDeletedMsg",
                            args: new object[] { coloredEmpName },
                            isError: false,
                            targetEmp: deletedEmployee
                        );
                    }
                }
                // حالت دوم: حذف یک رکورد تردد خاص از کارنامه کارمند
                else if (_deleteType == "Attendance")
                {
                    // فراخوانی سرویس پرسنل جهت حذف تردد همراه با کنترل مجوز DeleteEmployee در دیتابیس
                    var deletedAtt = await PersonnelSvc.DeleteAttendanceRecordAsync(_targetIdToDelete, actorAdminId);
                    if (deletedAtt != null)
                    {
                        // واکشی شیء کارمند مرتبط با این تردد جهت ثبت دقیق نام در تاریخچه اعلانات
                        var targetEmp = selectedEmployee ?? employees.FirstOrDefault(e => e.Id == deletedAtt.EmployeeId);
                        string empName = targetEmp?.FullName ?? string.Empty;

                        // قالب‌بندی نام کارمند با رنگ قرمز و فونت ضخیم جهت نمایش در اعلان
                        string coloredEmpName = $"<span style='color: #dc3545; font-weight: 900;'>«{empName}»</span>";

                        // استخراج تاریخ و ساعت رکورد تردد پیش از حذف جهت ثبت در لاگ رویداد
                        string? evDate = deletedAtt.ClockInTime?.ToString("yyyy-MM-dd");
                        string? evTime = deletedAtt.ClockInTime?.ToString("HH:mm");

                        // صدور اعلان شیشه‌ای چندزبانه و ثبت در تاریخچه سوپر ادمین با زیردسته ReportCard
                        TriggerToast(
                            category: "AdminPanel",
                            subCategory: "ReportCard",
                            messageKey: "PCal_AdminPanel_AttDeletedMsg",
                            args: new object[] { coloredEmpName },
                            isError: false,
                            targetEmp: targetEmp,
                            eventDate: evDate,
                            eventTime: evTime
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                // ثبت و نمایش پیغام خطا در صورت بروز مشکل غیرمنتظره در فرآیند حذف
                string subCat = _deleteType == "Employee" ? "EmployeeInfo" : "ReportCard";
                TriggerToast("AdminPanel", subCat, "PCal_AdminPanel_DeleteError", new object[] { ex.Message }, isError: true);
            }

            // ابتدا لیست‌های صفحه از دیتابیس تازه می‌شوند و سپس ساعات کارنامه مجدداً محاسبه می‌گردند
            await RefreshDataAsync();
            if (selectedEmployee != null && _deleteType == "Attendance")
            {
                CalculateFilteredHours(selectedEmployee.Id);
            }

            // بازرندر رابط کاربری
            await InvokeAsync(StateHasChanged);
        }


        // فراخوانی سرویس پرسنل جهت محاسبه ساعات موظفی، اضافه کاری، جمع کل و روزهای کاری ماه
        private void CalculateFilteredHours(int employeeId)
        {
            // ارسال اطلاعات تردد، فیلتر ماه، نوع تقویم و قوانین کاری به سرویس پرسنل برای محاسبه
            var summary = PersonnelSvc.CalculateEmployeeReportSummary(
                allAttendances: allAttendances,
                employeeId: employeeId,
                selectedMonthFilter: SelectedMonthFilter,
                calendarType: CalendarManager?.CalendarType ?? "Persian",
                settings: AdminState.CurrentSettings
            );

            // انتقال نتایج محاسبه‌شده به متغیرهای نمایشی کارنامه
            TotalRegularHours = summary.RegularHours;
            TotalOvertimeHours = summary.OvertimeHours;
            TotalCombinedHours = summary.TotalCombinedHours;
            TotalWorkedDays = summary.WorkedDays;
            TotalExpectedMonthDays = summary.ExpectedWorkingDaysInMonth;
        }
        // باز کردن پنجره تنظیمات قوانین کاری و بارگذاری مقادیر فعلی از سرور
        protected void OpenSettingsModal()
        {
            if (!canEditPerm || !AdminState.isCurrentUserSuperAdmin) return;
            CloseAllMobileDropdowns();

            var current = AdminState.CurrentSettings;
            settingsStartTime = current.RegularStartTime;
            settingsEndTime = current.RegularEndTime;
            selectedOffDays = current.OffDaysOfWeek.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();

            // بارگذاری لیست روزهای تعطیل خاص از تنظیمات سرور
            selectedSpecialHolidays = (current.SpecialHolidays ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(d => d.Trim())
                .ToList();
            // نمایش پنجره مودال تنظیمات
            showSettingsModal = true;
        }      
        // ذخیره خودکار و فوری تمامی تنظیمات کاری در دیتابیس به محض تغییر هر گزینه بدون نیاز به دکمه ذخیره
        protected async Task AutoSaveWorkSettingsAsync()
        {
            bool success = await AdminState.SaveWorkSettingsAsync(
                settingsStartTime,
                settingsEndTime,
                selectedOffDays,
                AdminState.CurrentSettings.EnableOvertimeCalculation,
                selectedSpecialHolidays
            );

            if (success && selectedEmployee != null)
            {
                CalculateFilteredHours(selectedEmployee.Id);
            }
        }

        // تغییر وضعیت روز تعطیل هفته همراه با ذخیره فوری در دیتابیس
        protected async Task ToggleOffDaySelectionAsync(string dayName, object? checkedValue)
        {
            bool isChecked = checkedValue is bool b && b;
            if (isChecked)
            {
                if (!selectedOffDays.Contains(dayName)) selectedOffDays.Add(dayName);
            }
            else
            {
                if (selectedOffDays.Contains(dayName)) selectedOffDays.Remove(dayName);
            }

            await AutoSaveWorkSettingsAsync();
        }

        // ذخیره فوری لیست جدید روزهای تعطیل خاص در سرور به محض تغییر در مودال
        protected async Task OnSpecialHolidaysUpdatedAsync(List<string> updatedHolidays)
        {
            selectedSpecialHolidays = updatedHolidays;
            await AutoSaveWorkSettingsAsync();
        }
        // هدایت مستقیم به صفحه ماهنامه جامع برای کارمند انتخاب‌شده از جدول یا کارنامه
        protected void OpenEmployeeMonthlyReport(int employeeId)
        {
            CloseAllMobileDropdowns();
            showModal = false;
            NavigationManager.NavigateTo($"/admin/monthly-report/{employeeId}");
        }


    }
}