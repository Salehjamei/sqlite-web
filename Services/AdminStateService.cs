using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Admin;

namespace sqlite_web.Services
{
    // سرویس متمرکز مدیریت وضعیت، احراز هویت، سطوح دسترسی و عملیات دیتابیسی مدیران سیستم با اسکوپ ایزوله
    public class AdminStateService
    {
        // تزریق کارخانه ساخت اسکوپ دیتابیس جهت جلوگیری از خطای هم‌زمانی DbContext در Blazor Server
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IJSRuntime _jsRuntime;
        private readonly NavigationManager _navigationManager;
        private readonly SystemErrorLoggerService _errorLogger;
        private readonly ImageStorageService _imageStorage;

        // مسیر تصویر پروفایل انتخاب‌شده در فرم ثبت یا ویرایش ادمین
        public string? FormAdminImagePath { get; set; }

        // شیء زنده ادمین آنلاین واکشی شده از دیتابیس
        public AdminUser? CurrentOnlineAdmin { get; private set; }

        // پرچم اصلی احراز هویت (سشن فعال)
        public bool IsAuthorized { get; private set; } = false;
        public string adminUsername => CurrentOnlineAdmin?.Username ?? "";
        public bool isCurrentUserSuperAdmin => CurrentOnlineAdmin?.IsSuperAdmin ?? false;
        public bool IsChecked { get; private set; } = false;

        // پرچم جلوگیری از ثبت تکراری لاگ آنلاین شدن در طول یک نشست فعال مرورگر
        private bool _hasLoggedOnlineSession = false;

        // رویداد مطلع‌سازی کامپوننت‌ها (مانند هدر لایوت) از تغییرات سشن ادمین
        public event Action? OnChange;

        // متغیرهای فرم مدیریت دسترسی ادمین‌ها
        public List<AdminUser> AdminList { get; set; } = new();
        public bool IsEditMode { get; set; } = false;
        public string FeedbackMessage { get; set; } = string.Empty;
        // نگهداری نام مدیر تازه واردشده جهت نمایش اعلان شیشه‌ای خوش‌آمدگویی پس از ورود به پنل مدیریت
        public string? PendingLoginWelcomeUsername { get; set; }

        // فیلدهای موقت بایند کادرهای ورودی فرم ثبت/ویرایش مدیر جدید
        public string FormAdminUsername { get; set; } = string.Empty;
        public string FormAdminPassword { get; set; } = string.Empty;
        public bool FormIsSuperAdmin { get; set; } = false;
        public bool FormCanAdd { get; set; } = false;
        public bool FormCanEdit { get; set; } = false;
        public bool FormCanDelete { get; set; } = false;

        // فیلدهای بایند مجوز مشاهده نقشه تردد پرسنل و مدیریت مکان‌ها و دسته‌بندی‌ها
        public bool FormCanViewLocationMap { get; set; } = false;
        public bool FormCanManageLocations { get; set; } = false;

        // فیلد ذخیره زنده تنظیمات کاری واکشی شده از سرور
        public WorkSettings CurrentSettings { get; set; } = new();
        private int? _editingAdminId = null;

        // سازنده سرویس با تزریق کارخانه اسکوپ دیتابیس برای اجرای ایزوله کوئری‌ها
        public AdminStateService(
            IServiceScopeFactory scopeFactory,
            IJSRuntime jsRuntime,
            NavigationManager navigationManager,
            SystemErrorLoggerService errorLogger,
            ImageStorageService imageStorage)
        {
            _scopeFactory = scopeFactory;
            _jsRuntime = jsRuntime;
            _navigationManager = navigationManager;
            _errorLogger = errorLogger;
            _imageStorage = imageStorage;
        }

        // متد نگهبان مرکزی جهت راستی‌آزمایی زنده بودن نشست و سوپر ادمین بودن کاربر در دیتابیس
        private async Task<AdminUser?> VerifySuperAdminInDbAsync(AppDbContext db)
        {
            if (CurrentOnlineAdmin == null || CurrentOnlineAdmin.Id <= 0)
                return null;

            var actor = await db.Admins
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == CurrentOnlineAdmin.Id);

            if (actor == null || !actor.IsSuperAdmin || actor.IsFrozen || actor.IsTokenStopped)
                return null;

            return actor;
        }

        // هدایت مستقیم کاربر به صفحه ورود مدیریتی
        public void RedirectToLogin() => _navigationManager.NavigateTo("/login", forceLoad: false);
        // پایش مرکزی و گارد امنیتی بررسی اصالت سشن، تشخیص انقضا یا مسدودسازی توکن و ثبت رویدادهای آنلاین شدن ادمین در سرور
        public async Task CheckAccessAndRedirectAsync()
        {
            try
            {
                // ایجاد اسکوپ مستقل دیتابیس جهت جلوگیری از تداخل هم‌زمانی در Blazor
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // واکشی توکن فعال موجود در حافظه مرورگر کلاینت
                var savedToken = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "admin_session_token");
                var currentUri = _navigationManager.Uri;

                // بررسی و راستی‌آزمایی توکن در دیتابیس با تمام شروط امنیتی سیستم
                AdminUser? verifiedAdmin = null;
                if (!string.IsNullOrEmpty(savedToken))
                {
                    verifiedAdmin = await db.Admins.AsNoTracking()
                        .FirstOrDefaultAsync(a => a.CurrentToken == savedToken
                                               && !a.IsFrozen
                                               && !a.IsTokenStopped
                                               && a.TokenExpireTime > DateTime.Now);

                    // بررسی علت نامعتبر شدن توکن ذخیره‌شده (انقضای زمانی یا محدود شدن توکن) جهت ثبت در سرور
                    if (verifiedAdmin == null)
                    {
                        var invalidAdmin = await db.Admins.FirstOrDefaultAsync(a => a.CurrentToken == savedToken);
                        if (invalidAdmin != null)
                        {
                            string coloredName = $"<span style='color: #dc3545; font-weight: 900;'>«{invalidAdmin.Username}»</span>";

                            // تشخیص انقضای زمانی توکن
                            if (invalidAdmin.TokenExpireTime <= DateTime.Now)
                            {
                                await RecordSecurityLogAsync(
                                    subCategory: "TokenExpired",
                                    messageKey: "PCal_Security_Log_TokenExpired",
                                    args: new object[] { coloredName },
                                    notificationType: "Error",
                                    actorAdminId: invalidAdmin.Id,
                                    actorAdminUsername: invalidAdmin.Username
                                );
                            }
                            // تشخیص محدود شدن توکن به دلیل فریز شدن حساب یا توقف دستی
                            else if (invalidAdmin.IsFrozen || invalidAdmin.IsTokenStopped)
                            {
                                await RecordSecurityLogAsync(
                                    subCategory: "TokenRestricted",
                                    messageKey: "PCal_Security_Log_TokenRestricted",
                                    args: new object[] { coloredName },
                                    notificationType: "Error",
                                    actorAdminId: invalidAdmin.Id,
                                    actorAdminUsername: invalidAdmin.Username
                                );
                            }

                            // پاکسازی توکن منقضی یا محدودشده از جدول ادمین جهت جلوگیری از ثبت لاگ تکراری
                            invalidAdmin.CurrentToken = null;
                            invalidAdmin.IsTokenStopped = true;
                            db.Admins.Update(invalidAdmin);
                            await db.SaveChangesAsync();
                        }
                    }
                }

                // مدیریت ورود به صفحه لاگین
                if (currentUri.Contains("/login", StringComparison.OrdinalIgnoreCase))
                {
                    if (verifiedAdmin != null)
                    {
                        FillAdminData(verifiedAdmin);
                        IsChecked = true;
                        NotifyStateChanged();
                        _navigationManager.NavigateTo("/admin/panel", forceLoad: false);
                        return;
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(savedToken))
                        {
                            await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "admin_session_token");
                        }
                        Reset();
                        IsChecked = true;
                        NotifyStateChanged();
                        return;
                    }
                }

                // تایید نشست معتبر ادمین آنلاین و ثبت رویداد آنلاین شدن در ابتدای نشست مرورگر
                if (verifiedAdmin != null)
                {
                    FillAdminData(verifiedAdmin);
                    IsChecked = true;

                    // ثبت رویداد آنلاین شدن ادمین هنگام باز کردن برنامه با توکن معتبر قبلی
                    if (!_hasLoggedOnlineSession)
                    {
                        _hasLoggedOnlineSession = true;
                        string coloredOnlineName = $"<span style='color: #dc3545; font-weight: 900;'>«{verifiedAdmin.Username}»</span>";
                        await RecordSecurityLogAsync(
                            subCategory: "AdminOnline",
                            messageKey: "PCal_Security_Log_AdminOnline",
                            args: new object[] { coloredOnlineName },
                            notificationType: "Info",
                            actorAdminId: verifiedAdmin.Id,
                            actorAdminUsername: verifiedAdmin.Username
                        );
                    }

                    NotifyStateChanged();
                    return;
                }

                // اگر توکن در دیتابیس وجود نداشت یا در تب دیگری ابطال/منقضی شده بود: قفل فوری وضعیت در تمام صفحات
                bool wasAuthorizedBefore = IsAuthorized;
                if (!string.IsNullOrEmpty(savedToken))
                {
                    try { await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "admin_session_token"); } catch { }
                }

                Reset();
                IsChecked = true;

                if (wasAuthorizedBefore)
                {
                    NotifyStateChanged();
                }

                // محافظت از مسیرهای مدیریتی و هدایت فوری به صفحه ورود در صورت ابطال نشست
                if (currentUri.Contains("/admin", StringComparison.OrdinalIgnoreCase))
                {
                    _navigationManager.NavigateTo("/login", forceLoad: true);
                }
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("statically rendered", StringComparison.OrdinalIgnoreCase)
                                         || ex.Message.Contains("JavaScript interop calls cannot be issued", StringComparison.OrdinalIgnoreCase))
            {
                // نادیده گرفتن خطای طبیعی مرحله پیش‌رندر اولیه سرور پیش از اتصال مرورگر
                return;
            }
            catch (Exception ex)
            {
                // ثبت تمامی خطاهای واقعی دیگر در لاگر مرکزی بک‌اند
                await _errorLogger.LogBackendErrorAsync("AdminStateService.CheckAccessAndRedirectAsync", ex, CurrentOnlineAdmin?.Id, adminUsername);
                return;
            }
            finally
            {
                if (!IsChecked)
                {
                    IsChecked = true;
                    NotifyStateChanged();
                }
            }
        }


        // مقداردهی اولیه و ساخت مدیر ارشد سیستم در اولین اجرای پروژه
        public async Task InitializeDefaultSuperAdminAsync()
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            await db.Database.EnsureCreatedAsync();
            if (!await db.Admins.AnyAsync())
            {
                db.Admins.Add(new AdminUser
                {
                    Username = "AdminTop",
                    Password = "AdminTop",
                    IsSuperAdmin = true,
                    CanAddEmployee = true,
                    CanEditEmployee = true,
                    CanDeleteEmployee = true,
                    CanViewLocationMap = true,
                    CanManageLocations = true,
                    IsFrozen = false,
                    IsTokenStopped = false
                });
                await db.SaveChangesAsync();
            }
        }
        // احراز هویت مدیر، تولید توکن نشست و ثبت رویداد ورود چندزبانه همراه با مختصات مکانی در تاریخچه اعلانات
        public async Task<bool> LoginAsync(string username, string password, string? clientLocation = null)
        {
            string currentLang = "fa";
            try
            {
                var storedLang = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "SystemLanguageSetting");
                if (!string.IsNullOrWhiteSpace(storedLang))
                {
                    currentLang = storedLang.Trim('"');
                }
            }
            catch { }

            var pCal = new sqlite_web.Components.Models.Calendar.PCalendar { CurrentLanguage = currentLang };
            string locDisplay = string.IsNullOrWhiteSpace(clientLocation)
                ? pCal.Translate("PCal_Loc_UnknownLocation")
                : clientLocation;

            try
            {
                // ایجاد اسکوپ مستقل دیتابیس جهت بررسی اعتبار نام کاربری و رمز عبور
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var admin = await db.Admins.FirstOrDefaultAsync(a =>
                    a.Username.ToLower() == username.ToLower() && a.Password == password);

                // ثبت تلاش ورود ناموفق همراه با موقعیت جغرافیایی در صورت اشتباه بودن نام کاربری یا رمز عبور
                if (admin == null)
                {
                    FeedbackMessage = pCal.Translate("PCal_Login_InvalidCredentials");
                    string coloredAttempt = $"<span style='color: #dc3545; font-weight: 900;'>«{username}»</span>";
                    await RecordSecurityLogAsync(
                        subCategory: "AdminLogin",
                        messageKey: "PCal_Security_Log_LoginFailedLoc",
                        args: new object[] { coloredAttempt, locDisplay },
                        notificationType: "Error",
                        actorAdminId: null,
                        actorAdminUsername: username
                    );
                    return false;
                }

                // ثبت تلاش ورود حساب مسدودشده (فریز) همراه با موقعیت جغرافیایی در تاریخچه امنیتی سرور
                if (admin.IsFrozen)
                {
                    FeedbackMessage = pCal.Translate("PCal_Login_AccountFrozen");
                    string coloredFrozen = $"<span style='color: #dc3545; font-weight: 900;'>«{admin.Username}»</span>";
                    await RecordSecurityLogAsync(
                        subCategory: "TokenRestricted",
                        messageKey: "PCal_Security_Log_LoginFrozenLoc",
                        args: new object[] { coloredFrozen, locDisplay },
                        notificationType: "Error",
                        actorAdminId: admin.Id,
                        actorAdminUsername: admin.Username
                    );
                    return false;
                }

                // تولید توکن منحصربه‌فرد برای سشن جدید و تعیین تاریخ انقضا
                string newToken = Guid.NewGuid().ToString("N");
                admin.CurrentToken = newToken;
                admin.IsTokenStopped = false;
                admin.TokenExpireTime = DateTime.Now.AddDays(31);

                db.Admins.Update(admin);
                await db.SaveChangesAsync();

                _hasLoggedOnlineSession = true;

                // ثبت رویداد ورود موفق ادمین همراه با موقعیت جغرافیایی در جدول تاریخچه اعلانات سرور
                string coloredLoginName = $"<span style='color: #dc3545; font-weight: 900;'>«{admin.Username}»</span>";
                await RecordSecurityLogAsync(
                    subCategory: "AdminLogin",
                    messageKey: "PCal_Security_Log_LoginSuccessLoc",
                    args: new object[] { coloredLoginName, locDisplay },
                    notificationType: "Success",
                    actorAdminId: admin.Id,
                    actorAdminUsername: admin.Username
                );

                // ذخیره فیزیکی توکن در مرورگر کلاینت جهت پایش‌های بعدی
                await _jsRuntime.InvokeVoidAsync("localStorage.setItem", "admin_session_token", newToken);
                FillAdminData(admin);

                FeedbackMessage = pCal.Translate("PCal_Login_SuccessFeedback");
                NotifyStateChanged();

                // انتقال مستقیم به صفحه مدیریت پرسنل
                _navigationManager.NavigateTo("/admin/panel", forceLoad: false);
                return true;
            }
            catch (Exception ex)
            {
                await _errorLogger.LogBackendErrorAsync("AdminStateService.LoginAsync", ex, null, username, null, currentLang);
                FeedbackMessage = pCal.Translate("PCal_Login_SystemError");
                return false;
            }
        }

        // ثبت تلاش ورود ناقص (خالی بودن نام کاربری یا رمز عبور) همراه با موقعیت جغرافیایی
        public async Task LogEmptyLoginAttemptAsync(string? attemptedUser, string? clientLocation = null)
        {
            string locText = string.IsNullOrWhiteSpace(clientLocation) ? "نامشخص" : clientLocation;
            string userLabel = string.IsNullOrWhiteSpace(attemptedUser) ? "خالی" : attemptedUser;
            string coloredUser = $"<span style='color: #dc3545; font-weight: 900;'>«{userLabel}»</span>";

            await RecordSecurityLogAsync(
                subCategory: "AdminLogin",
                messageKey: "PCal_Security_Log_LoginEmptyFieldsLoc",
                args: new object[] { coloredUser, locText },
                notificationType: "Warning",
                actorAdminId: null,
                actorAdminUsername: userLabel
            );
        }

        // متد خروج مرکزی سیستم، ابطال همزمان سشن و ثبت رویداد خروج در تاریخچه اعلانات
        public async Task LogoutAsync()
        {
            if (CurrentOnlineAdmin != null)
            {
                int logoutAdminId = CurrentOnlineAdmin.Id;
                string logoutAdminName = CurrentOnlineAdmin.Username;
                string coloredLogoutName = $"<span style='color: #dc3545; font-weight: 900;'>«{logoutAdminName}»</span>";

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    var admin = await db.Admins.FirstOrDefaultAsync(a => a.Id == logoutAdminId);
                    if (admin != null)
                    {
                        admin.CurrentToken = null;
                        admin.IsTokenStopped = true;
                        admin.TokenExpireTime = null;
                        db.Admins.Update(admin);
                        await db.SaveChangesAsync();
                    }

                    // ثبت رویداد خروج دستی ادمین در جدول اعلانات سرور
                    await RecordSecurityLogAsync(
                        subCategory: "AdminLogout",
                        messageKey: "PCal_Security_Log_LogoutSuccess",
                        args: new object[] { coloredLogoutName },
                        notificationType: "Info",
                        actorAdminId: logoutAdminId,
                        actorAdminUsername: logoutAdminName
                    );
                }
                catch { }
            }

            Reset();
            try { await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "admin_session_token"); } catch { }
            NotifyStateChanged();
            _navigationManager.NavigateTo("/login", forceLoad: true);
        }
        // واکشی ایزوله لیست کامل مدیران سیستم از دیتابیس بدون تداخل هم‌زمانی DbContext
        public async Task LoadAdminsDataAsync()
        {
            // ایجاد اسکوپ مستقل دیتابیس جهت خواندن لیست مدیران
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // بارگذاری غیرقابل ردیابی (AsNoTracking) لیست مدیران و اطلاع‌رسانی به رابط کاربری
            AdminList = await db.Admins.AsNoTracking().ToListAsync();
            NotifyStateChanged();
        }

        // ذخیره یا ویرایش اطلاعات و سطوح دسترسی مدیر در دیتابیس همراه با راستی‌آزمایی قطعی سوپر ادمین
        public async Task<bool> SaveAdminAsync()
        {
            // بررسی پر بودن فیلدهای اجباری نام کاربری و رمز عبور پیش از باز کردن اتصال دیتابیس
            if (string.IsNullOrWhiteSpace(FormAdminUsername) || string.IsNullOrWhiteSpace(FormAdminPassword))
                return false;

            // ایجاد اسکوپ مستقل دیتابیس برای اجرای تراکنش ایمن
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // قفل امنیتی: تنها سوپر ادمین زنده در دیتابیس مجاز به ایجاد یا ویرایش مدیران است
            if (await VerifySuperAdminInDbAsync(db) == null)
                return false;

            // بازیابی زبان فعال سیستم از حافظه مرورگر جهت ترجمه پیام‌های بازخورد
            string currentLang = "fa";
            try
            {
                var storedLang = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "SystemLanguageSetting");
                if (!string.IsNullOrWhiteSpace(storedLang))
                {
                    currentLang = storedLang.Trim('"');
                }
            }
            catch { }

            var pCal = new sqlite_web.Components.Models.Calendar.PCalendar { CurrentLanguage = currentLang };

            // حالت اول: ویرایش اطلاعات و سطوح دسترسی یک مدیر موجود در سیستم
            if (IsEditMode && _editingAdminId.HasValue)
            {
                // جستجوی رکورد مدیر هدف بر اساس شناسه در حال ویرایش
                var existingAdmin = await db.Admins.FirstOrDefaultAsync(a => a.Id == _editingAdminId.Value);
                if (existingAdmin != null)
                {
                    bool finalSuperAdminStatus = FormIsSuperAdmin;
                    existingAdmin.ImagePath = FormAdminImagePath;

                    // محافظت ساختاری: جلوگیری از حذف رتبه تنها سوپر ادمین کل سیستم
                    if (!FormIsSuperAdmin && existingAdmin.IsSuperAdmin)
                    {
                        int totalSuperAdmins = await db.Admins.CountAsync(a => a.IsSuperAdmin);
                        if (totalSuperAdmins <= 1)
                        {
                            FeedbackMessage = pCal.Translate("PCal_ManageAdmins_LastSuperAdminErr");
                            return false;
                        }
                    }

                    // به‌روزرسانی نام کاربری، رمز عبور و تمامی مجوزهای پرسنلی و موقعیت مکانی
                    existingAdmin.Username = FormAdminUsername;
                    existingAdmin.Password = FormAdminPassword;
                    existingAdmin.IsSuperAdmin = finalSuperAdminStatus;
                    existingAdmin.CanAddEmployee = FormCanAdd;
                    existingAdmin.CanEditEmployee = FormCanEdit;
                    existingAdmin.CanDeleteEmployee = FormCanDelete;
                    existingAdmin.CanViewLocationMap = FormCanViewLocationMap;
                    existingAdmin.CanManageLocations = FormCanManageLocations;

                    db.Admins.Update(existingAdmin);

                    // همگام‌سازی آنی نشست آنلاین در صورتی که مدیر در حال ویرایش پروفایل خودش باشد
                    if (CurrentOnlineAdmin != null && CurrentOnlineAdmin.Id == existingAdmin.Id)
                    {
                        CurrentOnlineAdmin = existingAdmin;
                    }
                }
            }
            // حالت دوم: ایجاد یک حساب مدیریتی جدید همراه با مجوزهای انتخاب‌شده
            else
            {
                db.Admins.Add(new AdminUser
                {
                    Username = FormAdminUsername,
                    Password = FormAdminPassword,
                    IsSuperAdmin = FormIsSuperAdmin,
                    CanAddEmployee = FormCanAdd,
                    CanEditEmployee = FormCanEdit,
                    CanDeleteEmployee = FormCanDelete,
                    CanViewLocationMap = FormCanViewLocationMap,
                    CanManageLocations = FormCanManageLocations,
                    ImagePath = FormAdminImagePath,
                    CreatedAt = DateTime.Now,
                    CreatedByAdminId = CurrentOnlineAdmin?.Id
                });
            }

            // ذخیره نهایی تغییرات، بارگذاری مجدد جدول مدیران و پاکسازی فرم
            await db.SaveChangesAsync();
            await LoadAdminsDataAsync();
            ClearForm();
            FeedbackMessage = pCal.Translate("PCal_ManageAdmins_SaveSuccess");
            return true;
        }
        // ذخیره تصویر پروفایل ادمین با استفاده از سرویس متمرکز اعتبارسنجی و فشرده‌سازی ImageStorageService
        public async Task<(bool Success, string ErrorKey)> UploadAdminAvatarAsync(Microsoft.AspNetCore.Components.Forms.IBrowserFile? file)
        {
            // بازیابی کد زبان ذخیره‌شده در حافظه مرورگر جهت ثبت دقیق لاگ خطاهای احتمالی
            string currentLang = "fa";
            try
            {
                var storedLang = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "SystemLanguageSetting");
                if (!string.IsNullOrWhiteSpace(storedLang)) currentLang = storedLang.Trim('"');
            }
            catch { }

            // ارسال فایل انتخاب‌شده به سرویس تصویر جهت بررسی فرمت، فشرده‌سازی و حذف تصویر قبلی
            var result = await _imageStorage.SaveCompressedImageAsync(
                file: file,
                subFolder: "admins",
                filePrefix: "admin",
                previousImageUrl: FormAdminImagePath,
                currentLanguage: currentLang,
                actorAdminId: CurrentOnlineAdmin?.Id,
                actorAdminUsername: adminUsername
            );

            // ثبت مسیر تصویر جدید در فرم و اطلاع‌رسانی به رابط کاربری در صورت موفقیت عملیات
            if (result.Success)
            {
                FormAdminImagePath = result.ImageUrl;
                NotifyStateChanged();
                return (true, string.Empty);
            }

            // بازگرداندن کلید خطای اعتبارسنجی فرمت یا حجم فایل جهت نمایش اعلان به مدیر
            return (false, result.ErrorKey);
        }

        // مسدودسازی (فریز) یا رفع مسدودی حساب مدیر غیرارشد با تایید مجوز سوپر ادمین در دیتابیس
        public async Task ToggleFreezeAdminAsync(int id, bool freezeStatus)
        {
            // جلوگیری از مسدودسازی حساب کاربری خود ادمین آنلاین
            if (CurrentOnlineAdmin != null && CurrentOnlineAdmin.Id == id) return;

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // راستی‌آزمایی مجوز سوپر ادمین پیش از تغییر وضعیت حساب
            if (await VerifySuperAdminInDbAsync(db) == null) return;

            var admin = await db.Admins.FirstOrDefaultAsync(a => a.Id == id);
            if (admin != null && !admin.IsSuperAdmin)
            {
                admin.IsFrozen = freezeStatus;

                // در صورت فریز شدن حساب، توکن نشست فعال او نیز بلافاصله ابطال می‌شود
                if (freezeStatus)
                {
                    admin.IsTokenStopped = true;
                    admin.CurrentToken = null;
                    admin.TokenExpireTime = null;
                }

                db.Admins.Update(admin);
                await db.SaveChangesAsync();
            }

            await LoadAdminsDataAsync();
        }

        // ابطال توکن نشست فعال یک مدیر با تایید مجوز سوپر ادمین در دیتابیس
        public async Task StopAdminTokenAsync(int id)
        {
            // جلوگیری از ابطال توکن خود ادمین آنلاین از این مسیر
            if (CurrentOnlineAdmin != null && CurrentOnlineAdmin.Id == id) return;

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // راستی‌آزمایی مجوز سوپر ادمین در دیتابیس
            if (await VerifySuperAdminInDbAsync(db) == null) return;

            var admin = await db.Admins.FirstOrDefaultAsync(a => a.Id == id);
            if (admin != null)
            {
                admin.IsTokenStopped = true;
                admin.CurrentToken = null;
                admin.TokenExpireTime = null;
                db.Admins.Update(admin);
                await db.SaveChangesAsync();
            }

            await LoadAdminsDataAsync();
        }

        // فعال‌سازی حالت ویرایش و بارگذاری مشخصات و مجوزهای مدیر در فیلدهای فرم
        public void StartEdit(AdminUser admin)
        {
            IsEditMode = true;
            _editingAdminId = admin.Id;
            FormAdminUsername = admin.Username;
            FormAdminPassword = admin.Password;
            FormAdminImagePath = admin.ImagePath;
            FormIsSuperAdmin = admin.IsSuperAdmin;
            FormCanAdd = admin.CanAddEmployee;
            FormCanEdit = admin.CanEditEmployee;
            FormCanDelete = admin.CanDeleteEmployee;
            FormCanViewLocationMap = admin.CanViewLocationMap;
            FormCanManageLocations = admin.CanManageLocations;
            NotifyStateChanged();
        }

        // لغو حالت ویرایش و پاکسازی کامل مقادیر فرم
        public void CancelEdit()
        {
            IsEditMode = false;
            ClearForm();
            NotifyStateChanged();
        }

        // حذف قطعی حساب مدیر غیرارشد با تایید مجوز سوپر ادمین و پاکسازی فایل تصویر او
        public async Task DeleteAdminAsync(int id)
        {
            // جلوگیری از حذف حساب کاربری خود ادمین آنلاین
            if (CurrentOnlineAdmin != null && CurrentOnlineAdmin.Id == id) return;

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // راستی‌آزمایی مجوز سوپر ادمین پیش از حذف رکورد
            if (await VerifySuperAdminInDbAsync(db) == null) return;

            var admin = await db.Admins.FirstOrDefaultAsync(a => a.Id == id);
            if (admin != null && !admin.IsSuperAdmin)
            {
                string? adminImageToDelete = admin.ImagePath;

                // حذف رکورد از دیتابیس و حذف فیزیکی فایل تصویر پروفایل از سرور
                db.Admins.Remove(admin);
                await db.SaveChangesAsync();
                _imageStorage.DeleteImageFile(adminImageToDelete);
            }

            await LoadAdminsDataAsync();
        }
        // پاکسازی کامل متغیرهای موقت فرم ثبت و ویرایش ادمین
        private void ClearForm()
        {
            FormAdminUsername = string.Empty;
            FormAdminPassword = string.Empty;
            FormIsSuperAdmin = false;
            FormCanAdd = false;
            FormCanEdit = false;
            FormCanDelete = false;
            _editingAdminId = null;
            FormAdminImagePath = null;
            FormCanViewLocationMap = false;
            FormCanManageLocations = false;
        }

        // پر کردن اطلاعات ادمین احراز هویت شده در وضعیت جاری نشست
        private void FillAdminData(AdminUser admin)
        {
            CurrentOnlineAdmin = admin;
            IsAuthorized = true;
        }

        // بازنشانی کامل نشست و پرچم‌های امنیتی هنگام خروج یا انقضای سشن
        private void Reset()
        {
            CurrentOnlineAdmin = null;
            IsAuthorized = false;
            _hasLoggedOnlineSession = false;
        }

        // بارگذاری ایزوله تنظیمات قوانین کاری از دیتابیس یا ساخت مقدار پیش‌فرض در اولین اجرا
        public async Task LoadWorkSettingsAsync()
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var settings = await db.Set<WorkSettings>().FirstOrDefaultAsync();
                if (settings == null)
                {
                    settings = new WorkSettings
                    {
                        RegularStartTime = "07:00",
                        RegularEndTime = "17:30",
                        OffDaysOfWeek = "Saturday,Sunday",
                        DeficitThresholdMinutes = 15
                    };
                    db.Set<WorkSettings>().Add(settings);
                    await db.SaveChangesAsync();
                }
                CurrentSettings = settings;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ هشدار دیتابیس در تنظیمات: {ex.Message}");
                CurrentSettings = new WorkSettings
                {
                    RegularStartTime = "07:00",
                    RegularEndTime = "17:30",
                    OffDaysOfWeek = "Saturday,Sunday",
                    DeficitThresholdMinutes = 15
                };
            }
            finally
            {
                NotifyStateChanged();
            }
        }

        // ذخیره تنظیمات قوانین کاری در دیتابیس همراه با راستی‌آزمایی مجوز سوپر ادمین
        public async Task<bool> SaveWorkSettingsAsync(
            string startTime,
            string endTime,
            List<string> offDays,
            bool enableOvertime = true,
            List<string>? specialHolidays = null)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // قفل امنیتی: تنها سوپر ادمین مجاز به تغییر قوانین ساعت کاری و تعطیلات است
                if (await VerifySuperAdminInDbAsync(db) == null)
                    return false;

                var settings = await db.Set<WorkSettings>().FirstOrDefaultAsync();
                if (settings != null)
                {
                    settings.RegularStartTime = startTime;
                    settings.RegularEndTime = endTime;
                    settings.OffDaysOfWeek = string.Join(",", offDays);
                    settings.EnableOvertimeCalculation = enableOvertime;
                    settings.DeficitThresholdMinutes = CurrentSettings.DeficitThresholdMinutes;

                    if (specialHolidays != null)
                    {
                        settings.SpecialHolidays = string.Join(",", specialHolidays);
                    }

                    db.Set<WorkSettings>().Update(settings);
                    await db.SaveChangesAsync();
                    CurrentSettings = settings;
                    NotifyStateChanged();
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                await _errorLogger.LogBackendErrorAsync("AdminStateService.SaveWorkSettingsAsync", ex, CurrentOnlineAdmin?.Id, adminUsername);
                return false;
            }
        }

        // ثبت ایزوله رویدادهای امنیتی (ورود، خروج، انقضای توکن و مسدودی) در جدول اعلانات سرور
        private async Task RecordSecurityLogAsync(
            string subCategory,
            string messageKey,
            object[]? args = null,
            string notificationType = "Info",
            int? actorAdminId = null,
            string actorAdminUsername = "System")
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var pCal = new sqlite_web.Components.Models.Calendar.PCalendar { CurrentLanguage = "fa" };
                var template = pCal.Translate(messageKey);
                var formattedMsg = (args != null && args.Length > 0) ? string.Format(template, args) : template;
                var cleanMsg = System.Text.RegularExpressions.Regex.Replace(formattedMsg, "<.*?>", string.Empty);
                var now = DateTime.Now;

                db.AdminNotificationLogs.Add(new AdminNotificationLog
                {
                    Category = "Security",
                    SubCategory = subCategory,
                    MessageKey = messageKey,
                    MessageArgs = (args != null && args.Length > 0) ? System.Text.Json.JsonSerializer.Serialize(args) : null,
                    Message = cleanMsg,
                    NotificationType = notificationType,
                    CreatedAt = now,
                    CreatedDate = now.ToString("yyyy-MM-dd"),
                    CreatedTime = now.ToString("HH:mm:ss"),
                    AdminId = actorAdminId,
                    AdminUsername = string.IsNullOrWhiteSpace(actorAdminUsername) ? "System" : actorAdminUsername,
                    EmployeeFullName = "-",
                    EmployeePersonnelCode = "-",
                    EmployeePhone = "-"
                });

                await db.SaveChangesAsync();
            }
            catch { }
        }

        // ارسال رویداد تغییر وضعیت به تمامی کامپوننت‌های مشترک
        private void NotifyStateChanged() => OnChange?.Invoke();

        // ارسال سیگنال بازرندر آنی به هدر و لایوت‌های متصل
        public void RefreshUIState() => OnChange?.Invoke();

        // واکشی ایزوله اطلاعات زنده یک مدیر از دیتابیس جهت نمایش در ماژول پروفایل
        public async Task<AdminUser?> GetAdminProfileByIdOrUsernameAsync(int? adminId, string? username = null)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (adminId.HasValue && adminId.Value > 0)
            {
                return await db.Admins.AsNoTracking().FirstOrDefaultAsync(a => a.Id == adminId.Value);
            }

            if (!string.IsNullOrWhiteSpace(username))
            {
                return await db.Admins.AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Username.ToLower() == username.Trim().ToLower());
            }

            return null;
        }
    }
}
