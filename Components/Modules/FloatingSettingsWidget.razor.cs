using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.JSInterop;
using sqlite_web.Services;
using System;
using System.Threading.Tasks;

namespace sqlite_web.Components.Modules
{
    // ماژول مستقل قطره‌ای چسبیده به دیواره صفحه با پنل شیشه‌ای تنظیمات شب/روز، زبان و تقویم
    public partial class FloatingSettingsWidget : AppBaseComponent, IDisposable
    {
        [Inject] public NavigationManager NavigationManager { get; set; } = default!;
        [Inject] public AdminStateService AdminState { get; set; } = default!;
        [Inject] public IJSRuntime JSRuntime { get; set; } = default!;

        protected bool IsOpen { get; set; } = false;
        protected string CurrentTheme { get; set; } = "light";

        // دیواره فعلی که قطره به آن چسبیده است ("right" یا "left")
        protected string DockPosition { get; set; } = "pos-top-right";

        private DotNetObjectReference<FloatingSettingsWidget>? _objRef;

        // مخفی‌سازی کامل در صفحه اصلی کیوسک (Home)
        protected bool IsHiddenOnCurrentPage
        {
            get
            {
                try
                {
                    var path = new Uri(NavigationManager.Uri).AbsolutePath.TrimEnd('/').ToLowerInvariant();
                    return string.IsNullOrEmpty(path) || path == "/" || path == "/home";
                }
                catch
                {
                    return false;
                }
            }
        }

        protected override void OnInitialized()
        {
            NavigationManager.LocationChanged += OnLocationChanged;
            if (AdminState != null)
            {
                AdminState.OnChange += OnExternalSettingsChanged;
            }
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                await SyncAllSettingsAsync();
                await ApplyThemeToBodyAsync();
                _objRef = DotNetObjectReference.Create(this);
                await InvokeAsync(StateHasChanged);
            }

            if (!IsHiddenOnCurrentPage && _objRef != null)
            {
                try { await JSRuntime.InvokeVoidAsync("initDropletPhysics", _objRef); } catch { }
            }
        }

        private async Task SyncAllSettingsAsync()
        {
            await LoadStoredLanguageAndCalendarAsync();

            if (CalendarManager != null)
            {
                CalendarManager.CurrentLanguage = CurrentLanguage;
            }

            try
            {
                var themeRes = await LocalStorage.GetAsync<string>("SystemThemeModeSetting");
                if (themeRes.Success && !string.IsNullOrWhiteSpace(themeRes.Value))
                    CurrentTheme = themeRes.Value;

                var posRes = await LocalStorage.GetAsync<string>("DropletDockPosSetting");
                if (posRes.Success && !string.IsNullOrWhiteSpace(posRes.Value))
                    DockPosition = posRes.Value;
            }
            catch { }
        }

        [JSInvokable]
        public async Task OnDropletSnappedFromJs(string newPos)
        {
            IsOpen = false;
            DockPosition = newPos;
            try { await LocalStorage.SetAsync("DropletDockPosSetting", newPos); } catch { }
            await InvokeAsync(StateHasChanged);
        }
        [JSInvokable]
        public async Task OnDropletClickedFromJs()
        {
            IsOpen = !IsOpen;
            await InvokeAsync(StateHasChanged);
        }

        private async Task ApplyThemeToBodyAsync()
        {
            try
            {
                string effectiveTheme = IsHiddenOnCurrentPage ? "light" : CurrentTheme;
                string classToAdd = effectiveTheme == "dark" ? "theme-dark-mode" : "theme-light-mode";
                string classToRemove = effectiveTheme == "dark" ? "theme-light-mode" : "theme-dark-mode";
                await JSRuntime.InvokeVoidAsync("eval", $"document.body.classList.remove('{classToRemove}'); document.body.classList.add('{classToAdd}');");
            }
            catch { }
        }

        protected async Task SetThemeModeAsync(string mode)
        {
            CurrentTheme = mode;
            try { await LocalStorage.SetAsync("SystemThemeModeSetting", mode); } catch { }
            await ApplyThemeToBodyAsync();
        }

        protected async Task SetLanguageAsync(string lang)
        {
            CurrentLanguage = lang;
            if (CalendarManager != null) CalendarManager.CurrentLanguage = lang;
            try { await LocalStorage.SetAsync("SystemLanguageSetting", lang); } catch { }
            AdminState?.RefreshUIState();
        }

        protected async Task SetCalendarAsync(string calType)
        {
            if (CalendarManager != null) CalendarManager.CalendarType = calType;
            try { await LocalStorage.SetAsync("SystemCalendarTypeSetting", calType); } catch { }
            AdminState?.RefreshUIState();
        }

        private async void OnLocationChanged(object? sender, LocationChangedEventArgs e)
        {
            IsOpen = false;
            await ApplyThemeToBodyAsync();
            await InvokeAsync(StateHasChanged);
        }

        private async void OnExternalSettingsChanged()
        {
            await SyncAllSettingsAsync();
            await InvokeAsync(StateHasChanged);
        }

        public void Dispose()
        {
            NavigationManager.LocationChanged -= OnLocationChanged;
            if (AdminState != null)
            {
                AdminState.OnChange -= OnExternalSettingsChanged;
            }
            _objRef?.Dispose();
        }
    }
}
