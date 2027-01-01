using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models;
using sqlite_web.Services;

namespace sqlite_web.Components.Pages
{
    public partial class Home : AppBaseComponent
    {
        // تزریق سرویس وضعیت و امنیت مدیران
        [Inject] public AdminStateService AdminState { get; set; } = default!;

        // تزریق سرویس موقعیت مکانی و اعتبارسنجی محدوده جغرافیایی
        [Inject] public GeoLocationService GeoService { get; set; } = default!;

        // تزریق سرویس ایزوله مدیریت پرسنل، دسته‌بندی‌ها و ترددها
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;

        // تزریق سرویس مرکزی ثبت خطاهای سیستمی در تاریخچه اعلانات
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;

        // نگهداری لیست پرسنل مجاز به نمایش در کیوسک
        private List<Employee> employees = new();

        // نگهداری لیست کامل سوابق تردد جهت تشخیص وضعیت حضور لحظه‌ای
        private List<Attendance> allAttendances = new();

        // نگهداری لیست کامل دسته‌بندی‌های سه‌سطحی پرسنل
        private List<PersonnelCategory> allCategories = new();

        // شناسه‌های انتخاب‌شده در فیلترهای سه‌سطحی کیوسک
        private int SelectedMainCatId { get; set; } = 0;
        private int SelectedSub1CatId { get; set; } = 0;
        private int SelectedSub2CatId { get; set; } = 0;

        // استخراج لیست دسته‌بندی‌های سطح اول، دوم و سوم از سرویس پرسنل
        private List<PersonnelCategory> MainCategoriesList => PersonnelSvc.GetMainCategories(allCategories);
        private List<PersonnelCategory> Sub1CategoriesList => PersonnelSvc.GetSub1Categories(allCategories, SelectedMainCatId);
        private List<PersonnelCategory> Sub2CategoriesList => PersonnelSvc.GetSub2Categories(allCategories, SelectedSub1CatId);

        // عبارت جستجوی متنی برای فیلتر آنی نام یا کد ملی پرسنل
        private string searchQuery = string.Empty;

        // بررسی فعال بودن نشست مدیریتی برای مجوز نمایش کیوسک
        private bool isAnyAdminLoggedIn => AdminState.IsAuthorized;

        // نگهداری کارمند انتخاب‌شده جهت نمایش در پنجره پروفایل و ثبت تردد کیوسک
        private Employee? selectedKioskEmployee;

        // کنترل وضعیت باز یا بسته بودن پنجره پروفایل کیوسک
        private bool showKioskProfileModal = false;

        // جلوگیری از ارسال هم‌زمان درخواست‌های تکراری ثبت ورود یا خروج
        private bool isProcessingAttendance = false;

        // اعمال هم‌زمان فیلتر دسته‌بندی سه‌سطحی و عبارت جستجو روی لیست پرسنل
        private IEnumerable<Employee> DisplayEmployees =>
            PersonnelSvc.FilterEmployees(employees, SelectedMainCatId, SelectedSub1CatId, SelectedSub2CatId, searchQuery);

        // تغییر فیلتر دسته اصلی، بازنشانی زیرمجموعه‌ها و ذخیره در حافظه مرورگر
        private async Task OnMainCatFilterChanged(ChangeEventArgs e)
        {
            SelectedMainCatId = int.TryParse(e.Value?.ToString(), out int id) ? id : 0;
            SelectedSub1CatId = 0;
            SelectedSub2CatId = 0;

            try
            {
                await LocalStorage.SetAsync("KioskSelectedMainCatId", SelectedMainCatId);
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("Home.SaveMainCategoryStorage", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // تغییر فیلتر دسته سطح دوم و بازنشانی دسته سطح سوم
        private void OnSub1CatFilterChanged(ChangeEventArgs e)
        {
            SelectedSub1CatId = int.TryParse(e.Value?.ToString(), out int id) ? id : 0;
            SelectedSub2CatId = 0;
        }

        // بررسی دسترسی امنیتی، بازیابی زبان، تنظیم فیلتر پیش‌فرض شعبه و بارگذاری داده‌های کیوسک
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                // راستی‌آزمایی اصالت توکن نشست مدیر برای فعال‌سازی کیوسک
                await AdminState.CheckAccessAndRedirectAsync();

                try
                {
                    // بازیابی زبان و تنظیمات ذخیره‌شده از حافظه رمزنگاری‌شده مرورگر
                    await LoadStoredLanguageAndCalendarAsync();

                    if (CalendarManager != null)
                    {
                        CalendarManager.CurrentLanguage = CurrentLanguage;
                    }
                }
                catch (Exception ex)
                {
                    await ErrorLogger.LogBackendErrorAsync("Home.OnAfterRenderStorage", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
                }

                // بارگذاری پرسنل، ترددها و دسته‌ها تنها در صورت مجاز بودن نشست
                if (AdminState.IsAuthorized)
                {
                    await LoadData();

                    try
                    {
                        var savedMainCat = await LocalStorage.GetAsync<int>("KioskSelectedMainCatId");
                        if (savedMainCat.Success && savedMainCat.Value > 0 && MainCategoriesList.Any(c => c.Id == savedMainCat.Value))
                        {
                            SelectedMainCatId = savedMainCat.Value;
                        }
                        else if (AdminState.CurrentAdminBranchId.HasValue && MainCategoriesList.Any(c => c.Id == AdminState.CurrentAdminBranchId.Value))
                        {
                            // انتخاب پیش‌فرض شعبه اختصاصی مدیر آنلاین در اولین ورود به کیوسک با حفظ امکان تغییر
                            SelectedMainCatId = AdminState.CurrentAdminBranchId.Value;
                        }
                    }
                    catch (Exception ex)
                    {
                        await ErrorLogger.LogBackendErrorAsync("Home.LoadMainCategoryStorage", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
                    }
                }

                await InvokeAsync(StateHasChanged);
            }
        }

        // واکشی ایزوله تمامی پرسنل مجاز به نمایش در کیوسک، ترددها و دسته‌بندی‌ها جهت پشتیبانی از تردد بین‌شعبه‌ای
        private async Task LoadData()
        {
            try
            {
                // بارگذاری بدون محدودیت شعبه جهت امکان ثبت تردد پرسنل اعزامی از سایر شعب در کیوسک
                employees = await PersonnelSvc.GetEmployeesAsync(onlyVisibleInKiosk: true, restrictedMainCategoryId: null);
                allAttendances = await PersonnelSvc.GetAllAttendancesAsync();
                allCategories = await PersonnelSvc.GetAllCategoriesAsync(restrictedMainCategoryId: null);

                // همگام‌سازی شیء کارمند باز در مودال در صورت به‌روزرسانی داده‌ها
                if (selectedKioskEmployee != null)
                {
                    selectedKioskEmployee = employees.FirstOrDefault(e => e.Id == selectedKioskEmployee.Id);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("Home.LoadData", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
                TriggerToast(
                    category: "Kiosk",
                    subCategory: "SystemError",
                    messageKey: "PCal_MainHome_LoadError",
                    args: new object[] { ex.InnerException?.Message ?? ex.Message },
                    isError: true
                );
            }
        }


        // باز کردن پنجره پروفایل و ثبت تردد کارمند همراه با تنظیم تقویم رسمی دسته اصلی او
        private async Task OpenKioskEmployeeProfile(Employee emp)
        {
            if (!await ValidateSessionAcrossTabsAsync())
            {
                CloseKioskEmployeeProfile();
                return;
            }
            if (!isAnyAdminLoggedIn || emp == null || emp.IsHiddenFromKiosk) return;

            // همگام‌سازی تقویم نمایشی پروفایل کیوسک با تقویم رسمی شعبه کارمند انتخاب‌شده
            if (CalendarManager == null) CalendarManager = new sqlite_web.Components.Models.Calendar.PCalendar();
            CalendarManager.CalendarType = PersonnelSvc.GetEmployeeOfficialCalendarType(emp, allCategories);

            isKioskTodayLogsExpanded = false;
            selectedKioskEmployee = emp;
            showKioskProfileModal = true;
        }


        // پاکسازی عبارت جستجوی متنی
        private void ClearSearch() => searchQuery = string.Empty;

        // واکشی آخرین رکورد تردد باز کارمند در صورت حضور فعال
        private Attendance? GetActiveOpenAttendance(int employeeId)
        {
            return allAttendances
                .Where(a => a.EmployeeId == employeeId && a.ClockOutTime == null)
                .OrderByDescending(a => a.ClockInTime)
                .FirstOrDefault();
        }

        // تشخیص اینکه آیا حضور فعلی کارمند توسط ادمین ثبت شده است یا خیر
        private bool IsPresentRecordedByAdmin(Attendance? activeRecord)
        {
            if (activeRecord == null) return false;
            return activeRecord.EntrySource == "AdminFast" || activeRecord.EntrySource == "AdminManual";
        }     

        // بستن پنجره پروفایل کیوسک و پاکسازی انتخاب فعلی
        private void CloseKioskEmployeeProfile()
        {
            showKioskProfileModal = false;
            selectedKioskEmployee = null;
            isKioskTodayLogsExpanded = false;
        }

        // استخراج محل کار و واحد سازمانی کارمند از سطوح اول و دوم دسته‌بندی
        private string GetEmployeeWorkplaceText(Employee emp)
        {
            var parts = new List<string>();
            if (emp.MainCategory != null && !string.IsNullOrWhiteSpace(emp.MainCategory.Title))
                parts.Add(emp.MainCategory.Title);
            if (emp.SubCategory1 != null && !string.IsNullOrWhiteSpace(emp.SubCategory1.Title))
                parts.Add(emp.SubCategory1.Title);

            return parts.Any() ? string.Join(" / ", parts) : "-";
        }

        // استخراج عنوان شغلی کارمند از سطح سوم دسته‌بندی
        private string GetEmployeeJobTitleText(Employee emp)
        {
            if (emp.SubCategory2 != null && !string.IsNullOrWhiteSpace(emp.SubCategory2.Title))
                return emp.SubCategory2.Title;

            return "-";
        }

        // استخراج نام ترجمه‌شده نوع تقویم فعال سیستم
        private string GetActiveCalendarTypeLabel()
        {
            string calKey = (CalendarManager?.CalendarType ?? "Persian") switch
            {
                "Gregorian" => "PCal_CalType_Gregorian",
                "Hijri" => "PCal_CalType_Hijri",
                "Turkish" => "PCal_CalType_Turkish",
                _ => "PCal_CalType_Persian"
            };
            return CalendarManager.Translate(calKey);
        }

        // ثبت ورود پرسنل در کیوسک با راستی‌آزمایی مجوز دستگاه، موقعیت مکانی و ثبت اعلان در سرور
        private async Task ClockIn(int employeeId)
        {      
            if (!await ValidateSessionAcrossTabsAsync())
            {
                CloseKioskEmployeeProfile();
                return;
            }

            // جلوگیری از ثبت در صورت غیرمجاز بودن نشست یا در حال پردازش بودن درخواست قبلی
            if (!isAnyAdminLoggedIn || isProcessingAttendance) return;

            var targetEmp = employees.FirstOrDefault(e => e.Id == employeeId);
            if (targetEmp == null || targetEmp.IsHiddenFromKiosk) return;

            isProcessingAttendance = true;
            try
            {
                // بررسی مجوز موقعیت مکانی فعلی دستگاه نسبت به محدوده مجاز دسته‌بندی کارمند
                var locCheck = await GeoService.ValidateEmployeeLocationAsync(targetEmp, AdminState.CurrentAdminBranchId);
                if (!locCheck.IsAllowed)
                {
                    string empDisplayName = targetEmp.FullName ?? "-";
                    object[] errorArgs = locCheck.ErrorKey == "PCal_Loc_OutOfRange"
                        ? new object[] { empDisplayName, locCheck.ClosestDistanceMeters }
                        : new object[] { empDisplayName };

                    // نمایش خطای خارج از محدوده یا عدم دسترسی موقعیت و ثبت در تاریخچه اعلانات
                    TriggerToast(
                        category: "Location",
                        subCategory: "PersonnelLocation",
                        messageKey: locCheck.ErrorKey,
                        args: errorArgs,
                        isError: true,
                        targetEmp: targetEmp
                    );
                    return;
                }

                // ثبت ایزوله رکورد ورود از طریق سرویس پرسنل همراه با جلوگیری از تردد باز تکراری
                var now = DateTime.Now;
                string? matchedLoc = locCheck.MatchedLocationName == "FreeMode" ? null : locCheck.MatchedLocationName;
                var clockInResult = await PersonnelSvc.RecordClockInAsync(
                    employeeId: employeeId,
                    clockInTime: now,
                    entrySource: "Kiosk",
                    coordinates: locCheck.Coordinates,
                    locationName: matchedLoc,
                    adminId: AdminState.CurrentOnlineAdmin?.Id
                );

                // نمایش هشدار در صورت وجود تردد باز قبلی برای کارمند
                if (!clockInResult.Success)
                {
                    TriggerToast(
                        category: "Kiosk",
                        subCategory: "Validation",
                        messageKey: "PCal_MainHome_AlreadyHasOpenRecord",
                        isError: true,
                        targetEmp: targetEmp
                    );
                    return;
                }

                var empName = targetEmp.FullName ?? CalendarManager.Translate("PCal_MainHome_DefaultUser");
                await LoadData();
                CloseKioskEmployeeProfile();

                // نمایش اعلان شیشه‌ای موفقیت ثبت ورود و ذخیره در تاریخچه اعلانات سرور
                TriggerToast(
                    category: "Kiosk",
                    subCategory: "Attendance",
                    messageKey: "PCal_MainHome_ClockInSuccess",
                    args: new object[] { empName },
                    isError: false,
                    targetEmp: targetEmp,
                    eventDate: now.ToString("yyyy-MM-dd"),
                    eventTime: now.ToString("HH:mm:ss")
                );

                // ثبت بی‌صدای مختصات مکانی ورود در جدول اعلانات سرور
                if (!string.IsNullOrEmpty(locCheck.Coordinates))
                {
                    string locTitle = matchedLoc ?? "-";
                    await GeoService.LogLocationAuditSilentlyAsync(
                        subCategory: "PersonnelLocation",
                        messageKey: "PCal_Loc_PersonnelClockInLog",
                        args: new object[] { empName, locTitle, locCheck.Coordinates },
                        actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                        actorAdminUsername: AdminState.CurrentOnlineAdmin?.Username ?? "Kiosk",
                        targetEmp: targetEmp,
                        eventDate: now.ToString("yyyy-MM-dd"),
                        eventTime: now.ToString("HH:mm:ss")
                    );
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("Home.ClockIn", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, targetEmp, CurrentLanguage);
                TriggerToast(
                    category: "Kiosk",
                    subCategory: "Attendance",
                    messageKey: "PCal_MainHome_ClockInError",
                    args: new object[] { ex.InnerException?.Message ?? ex.Message },
                    isError: true,
                    targetEmp: targetEmp
                );
            }
            finally
            {
                isProcessingAttendance = false;
            }
        }

        // ثبت خروج پرسنل در کیوسک با راستی‌آزمایی مجوز دستگاه، موقعیت مکانی و ثبت اعلان در سرور
        private async Task ClockOut(int attendanceId)
        {
            // در ابتدای ClockIn و ClockOut:
            if (!await ValidateSessionAcrossTabsAsync())
            {
                CloseKioskEmployeeProfile();
                return;
            }

            // جلوگیری از ثبت در صورت غیرمجاز بودن نشست یا در حال پردازش بودن درخواست قبلی
            if (!isAnyAdminLoggedIn || isProcessingAttendance) return;

            Employee? targetEmp = null;
            isProcessingAttendance = true;
            try
            {
                var record = allAttendances.FirstOrDefault(a => a.Id == attendanceId && a.ClockOutTime == null);
                if (record != null)
                {
                    targetEmp = employees.FirstOrDefault(e => e.Id == record.EmployeeId);
                    if (targetEmp == null || targetEmp.IsHiddenFromKiosk) return;

                    // بررسی مجوز موقعیت مکانی فعلی دستگاه در لحظه ثبت خروج کارمند
                    var locCheck = await GeoService.ValidateEmployeeLocationAsync(targetEmp, AdminState.CurrentAdminBranchId);
                    if (!locCheck.IsAllowed)
                    {
                        string empDisplayName = targetEmp.FullName ?? "-";
                        object[] errorArgs = locCheck.ErrorKey == "PCal_Loc_OutOfRange"
                            ? new object[] { empDisplayName, locCheck.ClosestDistanceMeters }
                            : new object[] { empDisplayName };

                        // نمایش خطای خارج از محدوده یا عدم دسترسی موقعیت و ثبت در تاریخچه اعلانات
                        TriggerToast(
                            category: "Location",
                            subCategory: "PersonnelLocation",
                            messageKey: locCheck.ErrorKey,
                            args: errorArgs,
                            isError: true,
                            targetEmp: targetEmp
                        );
                        return;
                    }

                    // به‌روزرسانی زمان خروج و مختصات مکانی از طریق سرویس پرسنل
                    var now = DateTime.Now;
                    var updated = await PersonnelSvc.RecordClockOutAsync(
                        attendanceId: attendanceId,
                        clockOutTime: now,
                        coordinates: locCheck.Coordinates,
                        adminId: AdminState.CurrentOnlineAdmin?.Id
                    );

                    if (updated != null)
                    {
                        var empName = targetEmp.FullName ?? CalendarManager.Translate("PCal_MainHome_DefaultUser");
                        await LoadData();
                        CloseKioskEmployeeProfile();

                        // نمایش اعلان شیشه‌ای موفقیت ثبت خروج و ذخیره در تاریخچه اعلانات سرور
                        TriggerToast(
                            category: "Kiosk",
                            subCategory: "Attendance",
                            messageKey: "PCal_MainHome_ClockOutSuccess",
                            args: new object[] { empName },
                            isError: false,
                            targetEmp: targetEmp,
                            eventDate: now.ToString("yyyy-MM-dd"),
                            eventTime: now.ToString("HH:mm:ss")
                        );

                        // ثبت بی‌صدای مختصات مکانی خروج در جدول اعلانات سرور
                        if (!string.IsNullOrEmpty(locCheck.Coordinates))
                        {
                            string locTitle = locCheck.MatchedLocationName == "FreeMode" ? "-" : locCheck.MatchedLocationName;
                            await GeoService.LogLocationAuditSilentlyAsync(
                                subCategory: "PersonnelLocation",
                                messageKey: "PCal_Loc_PersonnelClockOutLog",
                                args: new object[] { empName, locTitle, locCheck.Coordinates },
                                actorAdminId: AdminState.CurrentOnlineAdmin?.Id,
                                actorAdminUsername: AdminState.CurrentOnlineAdmin?.Username ?? "Kiosk",
                                targetEmp: targetEmp,
                                eventDate: now.ToString("yyyy-MM-dd"),
                                eventTime: now.ToString("HH:mm:ss")
                            );
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("Home.ClockOut", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, targetEmp, CurrentLanguage);
                TriggerToast(
                    category: "Kiosk",
                    subCategory: "Attendance",
                    messageKey: "PCal_MainHome_ClockOutError",
                    args: new object[] { ex.InnerException?.Message ?? ex.Message },
                    isError: true,
                    targetEmp: targetEmp
                );
            }
            finally
            {
                isProcessingAttendance = false;
            }
        }
        // بررسی تعطیل بودن یک تاریخ مشخص بر اساس روزهای تعطیل هفته و روزهای تعطیل خاص تنظیمات
        private bool IsDateHoliday(DateTime date)
        {
            var settings = AdminState.CurrentSettings;

            var offDays = (settings?.OffDaysOfWeek ?? "Saturday,Sunday")
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(d => d.Trim())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var specialHolidays = (settings?.SpecialHolidays ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(d => d.Trim())
                .ToHashSet();

            return offDays.Contains(date.DayOfWeek.ToString()) ||
                   specialHolidays.Contains(date.ToString("yyyy-MM-dd"));
        }

        // محاسبه تجمیعی و تفکیک‌شده کل کارکرد موظفی و اضافه‌کاری امروز (شامل ترددهای قبلی امروز + تردد باز فعلی)
        private (int RegularMinutes, int OvertimeMinutes) GetLivePresenceBreakdown(int employeeId)
        {
            DateTime now = DateTime.Now;
            DateTime today = now.Date;

            var todayLogs = allAttendances
                .Where(a => a.EmployeeId == employeeId
                         && a.ClockInTime.HasValue
                         && a.ClockInTime.Value.Date == today)
                .OrderBy(a => a.ClockInTime)
                .ToList();

            if (!todayLogs.Any())
                return (0, 0);

            var settings = AdminState.CurrentSettings;
            bool isOvertimeEnabled = settings?.EnableOvertimeCalculation ?? true;
            bool isTodayHoliday = IsDateHoliday(today);

            TimeSpan regStart = TimeSpan.TryParse(settings?.RegularStartTime ?? "07:00", out var s) ? s : TimeSpan.FromHours(7);
            TimeSpan regEnd = TimeSpan.TryParse(settings?.RegularEndTime ?? "17:30", out var e) ? e : TimeSpan.FromHours(17).Add(TimeSpan.FromMinutes(30));

            DateTime shiftStart = today.Add(regStart);
            DateTime shiftEnd = today.Add(regEnd);

            double totalRegularMins = 0;
            double totalOvertimeMins = 0;

            foreach (var log in todayLogs)
            {
                DateTime cIn = log.ClockInTime!.Value;
                DateTime cOut = log.ClockOutTime ?? now;

                if (cOut <= cIn)
                    continue;

                if (isTodayHoliday)
                {
                    if (isOvertimeEnabled)
                        totalOvertimeMins += (cOut - cIn).TotalMinutes;
                    continue;
                }

                if (isOvertimeEnabled && cIn < shiftStart)
                {
                    DateTime earlyEnd = cOut < shiftStart ? cOut : shiftStart;
                    totalOvertimeMins += (earlyEnd - cIn).TotalMinutes;
                }

                DateTime effectiveStart = cIn > shiftStart ? cIn : shiftStart;
                DateTime effectiveEnd = cOut < shiftEnd ? cOut : shiftEnd;
                if (effectiveEnd > effectiveStart)
                    totalRegularMins += (effectiveEnd - effectiveStart).TotalMinutes;

                if (isOvertimeEnabled && cOut > shiftEnd)
                {
                    DateTime lateStart = cIn > shiftEnd ? cIn : shiftEnd;
                    totalOvertimeMins += (cOut - lateStart).TotalMinutes;
                }
            }

            int finalReg = totalRegularMins > 0 ? (int)Math.Floor(totalRegularMins) : 0;
            int finalOver = totalOvertimeMins > 0 ? (int)Math.Floor(totalOvertimeMins) : 0;
            return (finalReg, finalOver);
        }

        // کنترل وضعیت باز یا بسته بودن کشوی نمایش بیش از ۲ تردد امروز در پروفایل کیوسک
        private bool isKioskTodayLogsExpanded = false;

        // واکشی نزولی ترددهای امروز جهت نمایش جدیدترین تردد در بالاترین ردیف
        private List<Attendance> GetTodayEmployeeLogs(int employeeId)
        {
            DateTime today = DateTime.Today;
            return allAttendances
                .Where(a => a.EmployeeId == employeeId
                         && a.ClockInTime.HasValue
                         && a.ClockInTime.Value.Date == today)
                .OrderByDescending(a => a.ClockInTime)
                .ToList();
        }

        // قالب‌بندی دقایق به رشته استاندارد ساعت و دقیقه
        private string FormatMinutesToHHMM(int totalMinutes)
        {
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }
    }
}
