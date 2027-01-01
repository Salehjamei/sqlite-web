using Microsoft.AspNetCore.Components;
using sqlite_web.Components.Models;
using sqlite_web.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل نمایش درختواره تصویری و شیشه‌ای دسته‌بندی‌های سه‌سطحی همراه با جستجوی درختی، ویرایش، افزودن و اعلان زنده
    public partial class CategoryTreeModal : AppBaseComponent
    {
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public GeoLocationService GeoService { get; set; } = default!;
        [Inject] public PersonnelService PersonnelSvc { get; set; } = default!;
        [Inject] public SystemErrorLoggerService ErrorLogger { get; set; } = default!;

        // کنترل وضعیت باز یا بسته بودن مودال درختواره
        [Parameter] public bool Show { get; set; } = false;
        [Parameter] public EventCallback<bool> ShowChanged { get; set; }

        // شناسه اولیه دسته‌ای که کاربر روی آن کلیک کرده است
        [Parameter] public int InitialCategoryId { get; set; } = 0;

        // لیست کامل دسته‌بندی‌های بارگذاری‌شده از صفحه والد
        [Parameter] public List<PersonnelCategory> Categories { get; set; } = new();

        // رویداد اطلاع‌رسانی به صفحه والد جهت تازه‌سازی داده‌ها پس از افزودن، ویرایش یا حذف
        [Parameter] public EventCallback OnCategoriesChanged { get; set; }

        // شناسه دسته فعال انتخاب‌شده درون درختواره
        protected int ActiveCategoryId { get; set; } = 0;

        // عبارت جستجوی زنده درون درختواره
        protected string TreeSearchQuery { get; set; } = string.Empty;

        // متغیرهای افزودن دسته جدید در سطح اصلی یا زیرمجموعه دسته انتخاب‌شده
        protected string NewRootCategoryTitle { get; set; } = string.Empty;
        protected string NewChildCategoryTitle { get; set; } = string.Empty;

        // متغیرهای کنترل ویرایش سریع عنوان یک گره در درختواره
        protected int? EditingCategoryId { get; set; } = null;
        protected string EditingCategoryTitle { get; set; } = string.Empty;

        // بررسی مجوز مدیریت مکان‌ها و دسته‌بندی‌ها برای مدیر آنلاین
        protected bool CanManage => AdminState.isCurrentUserSuperAdmin || (AdminState.CurrentOnlineAdmin?.CanManageLocations ?? false);

        // موجودیت دسته فعال انتخاب‌شده در درختواره
        protected PersonnelCategory? ActiveCategory => Categories.FirstOrDefault(c => c.Id == ActiveCategoryId);

        // استخراج شناسه‌های مجاز برای نمایش در حالت جستجو (شامل گره‌های منطبق + تمام والدین + تمام فرزندان آن‌ها)
        protected HashSet<int> VisibleSearchCategoryIds
        {
            get
            {
                if (string.IsNullOrWhiteSpace(TreeSearchQuery))
                    return Categories.Select(c => c.Id).ToHashSet();

                string q = TreeSearchQuery.Trim();
                var matched = Categories
                    .Where(c => !string.IsNullOrEmpty(c.Title) && c.Title.Contains(q, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var visible = new HashSet<int>();
                foreach (var item in matched)
                {
                    visible.Add(item.Id);

                    // افزودن تمام اجداد والد تا ریشه
                    var parent = item.ParentId.HasValue ? Categories.FirstOrDefault(c => c.Id == item.ParentId.Value) : null;
                    while (parent != null)
                    {
                        visible.Add(parent.Id);
                        parent = parent.ParentId.HasValue ? Categories.FirstOrDefault(c => c.Id == parent.ParentId.Value) : null;
                    }

                    // افزودن تمام زیرمجموعه‌های فرزند
                    var children = Categories.Where(c => c.ParentId == item.Id).ToList();
                    foreach (var ch in children)
                    {
                        visible.Add(ch.Id);
                        foreach (var grandCh in Categories.Where(gc => gc.ParentId == ch.Id))
                        {
                            visible.Add(grandCh.Id);
                        }
                    }
                }

                return visible;
            }
        }

        // شناسه‌های مسیر فعال از ریشه تا دسته انتخاب‌شده جهت برجسته‌سازی مسیر و کم‌رنگ کردن سایر شاخه‌ها
        protected HashSet<int> ActivePathIds
        {
            get
            {
                var path = new HashSet<int>();
                var current = ActiveCategory;
                while (current != null)
                {
                    path.Add(current.Id);
                    current = current.ParentId.HasValue
                        ? Categories.FirstOrDefault(c => c.Id == current.ParentId.Value)
                        : null;
                }
                return path;
            }
        }

        // شناسه دسته اصلی (ریشه) مربوط به مسیر انتخاب‌شده فعلی
        protected int ActiveRootId
        {
            get
            {
                var current = ActiveCategory;
                if (current == null) return 0;
                while (current.ParentId.HasValue)
                {
                    var parent = Categories.FirstOrDefault(c => c.Id == current.ParentId.Value);
                    if (parent == null) break;
                    current = parent;
                }
                return current.Id;
            }
        }

        // نگهداری آخرین شناسه اولیه اعمال‌شده جهت جلوگیری از بازگشت فوکوس هنگام کلیک روی گره‌های دیگر
        private int _lastAppliedInitialId = 0;

        // مقداردهی اولیه گره انتخاب‌شده صرفاً در زمان باز شدن مودال و همگام‌سازی زبان
        protected override async Task OnParametersSetAsync()
        {
            if (!Show)
            {
                EditingCategoryId = null;
                TreeSearchQuery = string.Empty;
                _lastAppliedInitialId = 0;
                return;
            }

            await LoadStoredLanguageAndCalendarAsync();
            if (CalendarManager != null)
                CalendarManager.CurrentLanguage = CurrentLanguage;

            if (InitialCategoryId > 0 && _lastAppliedInitialId != InitialCategoryId && Categories.Any(c => c.Id == InitialCategoryId))
            {
                _lastAppliedInitialId = InitialCategoryId;
                ActiveCategoryId = InitialCategoryId;
            }
            else if (ActiveCategoryId == 0 && Categories.Any())
            {
                ActiveCategoryId = Categories.First().Id;
            }
        }

        // جستجوی زنده در درختواره و اعمال خودکار چشمک‌زن و رنگ مسیر روی اولین گره منطبق
        protected void OnTreeSearchInput(ChangeEventArgs e)
        {
            TreeSearchQuery = e.Value?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(TreeSearchQuery)) return;

            string q = TreeSearchQuery.Trim();
            var firstMatch = Categories
                .OrderBy(c => c.Level)
                .ThenBy(c => c.Id)
                .FirstOrDefault(c => !string.IsNullOrEmpty(c.Title) && c.Title.Contains(q, StringComparison.OrdinalIgnoreCase));

            if (firstMatch != null)
            {
                ActiveCategoryId = firstMatch.Id;
                EditingCategoryId = null;
            }
        }

        // انتخاب یک گره جدید درون درختواره و انتقال انیمیشن چشمک‌زن و مسیر فعال به آن
        protected void SelectTreeNode(int categoryId)
        {
            ActiveCategoryId = categoryId;
            EditingCategoryId = null;
            NewChildCategoryTitle = string.Empty;
        }

        // افزودن دسته اصلی (سطح ۱) از داخل مودال درختواره همراه با نمایش اعلان شیشه‌ای
        protected async Task AddRootCategoryInTreeAsync()
        {
            if (!CanManage || string.IsNullOrWhiteSpace(NewRootCategoryTitle)) return;

            try
            {
                string title = NewRootCategoryTitle.Trim();
                bool added = await GeoService.AddPersonnelCategoryAsync(title, 1, null, AdminState.CurrentOnlineAdmin?.Id);
                if (added)
                {
                    NewRootCategoryTitle = string.Empty;
                    if (OnCategoriesChanged.HasDelegate)
                        await OnCategoriesChanged.InvokeAsync();

                    var created = Categories.OrderByDescending(c => c.Id).FirstOrDefault(c => c.Title == title && c.Level == 1);
                    if (created != null) ActiveCategoryId = created.Id;

                    string coloredTitle = $"<span style='color: #dc3545; font-weight: 900;'>«{title}»</span>";
                    TriggerToast("Location", "AllowedLocation", "PCal_Loc_CategoryAddedLog", new object[] { coloredTitle }, false);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("CategoryTreeModal.AddRootCategoryInTreeAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // افزودن زیرمجموعه مستقیم زیر گره انتخاب‌شده فعلی همراه با نمایش اعلان شیشه‌ای
        protected async Task AddChildUnderActiveAsync()
        {
            var parent = ActiveCategory;
            if (!CanManage || parent == null || parent.Level >= 3 || string.IsNullOrWhiteSpace(NewChildCategoryTitle)) return;

            try
            {
                string title = NewChildCategoryTitle.Trim();
                int nextLevel = parent.Level + 1;
                bool added = await GeoService.AddPersonnelCategoryAsync(title, nextLevel, parent.Id, AdminState.CurrentOnlineAdmin?.Id);
                if (added)
                {
                    NewChildCategoryTitle = string.Empty;
                    if (OnCategoriesChanged.HasDelegate)
                        await OnCategoriesChanged.InvokeAsync();

                    var created = Categories.OrderByDescending(c => c.Id).FirstOrDefault(c => c.Title == title && c.ParentId == parent.Id);
                    if (created != null) ActiveCategoryId = created.Id;

                    string coloredTitle = $"<span style='color: #dc3545; font-weight: 900;'>«{title}»</span>";
                    TriggerToast("Location", "AllowedLocation", "PCal_Loc_CategoryAddedLog", new object[] { coloredTitle }, false);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("CategoryTreeModal.AddChildUnderActiveAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // فعال‌سازی حالت ویرایش عنوان گره همراه با انتقال خودکار چشمک‌زن و رنگ مسیر به همان گره
        protected void StartEditNode(PersonnelCategory cat)
        {
            if (!CanManage) return;
            ActiveCategoryId = cat.Id;
            EditingCategoryId = cat.Id;
            EditingCategoryTitle = cat.Title;
        }

        // ذخیره عنوان جدید گره در دیتابیس همراه با نمایش اعلان شیشه‌ای
        protected async Task SaveEditNodeAsync(int categoryId)
        {
            if (!CanManage || string.IsNullOrWhiteSpace(EditingCategoryTitle)) return;

            try
            {
                string cleanTitle = EditingCategoryTitle.Trim();
                bool updated = await GeoService.UpdatePersonnelCategoryTitleAsync(categoryId, cleanTitle, AdminState.CurrentOnlineAdmin?.Id);
                if (updated)
                {
                    EditingCategoryId = null;
                    if (OnCategoriesChanged.HasDelegate)
                        await OnCategoriesChanged.InvokeAsync();

                    string coloredTitle = $"<span style='color: #0d6efd; font-weight: 900;'>«{cleanTitle}»</span>";
                    TriggerToast("Location", "AllowedLocation", "PCal_Loc_CategoryUpdatedLog", new object[] { coloredTitle }, false);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("CategoryTreeModal.SaveEditNodeAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // حذف یک گره از درختواره، انتقال انتخاب به گره والد و نمایش اعلان شیشه‌ای
        protected async Task DeleteNodeAsync(PersonnelCategory cat)
        {
            if (!CanManage) return;

            try
            {
                int? fallbackParentId = cat.ParentId;
                string deletedTitle = cat.Title;
                bool deleted = await GeoService.DeletePersonnelCategoryAsync(cat.Id, AdminState.CurrentOnlineAdmin?.Id);
                if (deleted)
                {
                    if (OnCategoriesChanged.HasDelegate)
                        await OnCategoriesChanged.InvokeAsync();

                    if (ActiveCategoryId == cat.Id)
                    {
                        ActiveCategoryId = fallbackParentId ?? Categories.FirstOrDefault()?.Id ?? 0;
                    }

                    string coloredName = $"<span style='color: #dc3545; font-weight: 900;'>«{deletedTitle}»</span>";
                    TriggerToast("Location", "AllowedLocation", "PCal_Loc_CategoryDeletedLog", new object[] { coloredName }, false);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("CategoryTreeModal.DeleteNodeAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

        // بستن مودال درختواره
        protected async Task CloseModalAsync()
        {
            Show = false;
            EditingCategoryId = null;
            TreeSearchQuery = string.Empty;
            await ShowChanged.InvokeAsync(false);
        }
        // تغییر نوع تقویم رسمی محاسبات و اسناد برای دسته اصلی انتخاب‌شده در درختواره
        protected async Task ChangeActiveRootCalendarTypeAsync(ChangeEventArgs e)
        {
            if (!CanManage || ActiveCategory == null || ActiveCategory.Level != 1) return;
            string newCalType = e.Value?.ToString() ?? "Persian";

            try
            {
                bool ok = await GeoService.UpdateMainCategoryCalendarTypeAsync(ActiveCategory.Id, newCalType, AdminState.CurrentOnlineAdmin?.Id);
                if (ok)
                {
                    ActiveCategory.CalendarType = newCalType;
                    if (OnCategoriesChanged.HasDelegate)
                        await OnCategoriesChanged.InvokeAsync();

                    string coloredTitle = $"<span style='color: #0d6efd; font-weight: 900;'>«{ActiveCategory.Title}»</span>";
                    TriggerToast("Location", "AllowedLocation", "PCal_Loc_CategoryUpdatedLog", new object[] { coloredTitle }, false);
                }
            }
            catch (Exception ex)
            {
                await ErrorLogger.LogBackendErrorAsync("CategoryTreeModal.ChangeActiveRootCalendarTypeAsync", ex, AdminState.CurrentOnlineAdmin?.Id, AdminState.adminUsername, null, CurrentLanguage);
            }
        }

    }
}
