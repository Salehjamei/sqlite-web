using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using sqlite_web.Services;
using System.Threading.Tasks;

namespace sqlite_web.Components.Pages
{
    // ارث‌بری از AppBaseComponent جهت بارگذاری خودکار زبان و دسترسی به حافظه مرورگر
    public partial class Login : AppBaseComponent
    {
        [Inject] private NavigationManager NavigationManager { get; set; } = default!;
        [Inject] private GeoLocationService GeoService { get; set; } = default!;
        [Inject] private IJSRuntime JSRuntime { get; set; } = default!;

        [SupplyParameterFromForm]
        public string? Username { get; set; }

        [SupplyParameterFromForm]
        public string? Password { get; set; }

        // نگهداری نام فیلد دارای خطای اعتبارسنجی ("Username", "Password", "Both") جهت قرمز کردن کادر
        protected string LoginErrorField { get; set; } = string.Empty;

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                await LoadStoredLanguageAndCalendarAsync();
                await AdminState.CheckAccessAndRedirectAsync();

                if (AdminState.IsAuthorized)
                {
                    NavigationManager.NavigateTo("/admin/panel", forceLoad: false);
                }

                await InvokeAsync(StateHasChanged);
            }
        }

        // تغییر آنلاین زبان صفحه لاگین و ذخیره ماندگار در حافظه مرورگر
        protected async Task ChangeLoginLanguage(string lang)
        {
            CurrentLanguage = lang;
            if (CalendarManager != null)
            {
                CalendarManager.CurrentLanguage = lang;
            }
            try
            {
                await LocalStorage.SetAsync("SystemLanguageSetting", lang);
            }
            catch { }
            await InvokeAsync(StateHasChanged);
        }

        // انتقال فوکوس خودکار و انتخاب متن داخل اینپوت خطادار در مرورگر
        private async Task FocusLoginInputAsync(string elementId)
        {
            await InvokeAsync(StateHasChanged);
            try
            {
                await JSRuntime.InvokeVoidAsync("eval", $"setTimeout(function() {{ var el = document.getElementById('{elementId}'); if(el) {{ el.focus(); el.select(); }} }}, 40);");
            }
            catch { }
        }

        // بررسی فرم ورود، قرمز کردن کادر خالی یا خطادار، فوکوس خودکار و ورود به پنل مدیریت
        private async Task HandleLogin()
        {
            LoginErrorField = string.Empty;
            AdminState.FeedbackMessage = string.Empty;

            bool isUserEmpty = string.IsNullOrWhiteSpace(Username);
            bool isPassEmpty = string.IsNullOrWhiteSpace(Password);

            // دریافت مختصات جغرافیایی دستگاه در لحظه تلاش برای ورود
            var locResult = await GeoService.GetCurrentDeviceLocationAsync();
            string? coords = locResult.Success ? locResult.FormattedCoordinates : null;

            // بررسی خالی بودن نام کاربری یا رمز عبور
            if (isUserEmpty || isPassEmpty)
            {
                LoginErrorField = (isUserEmpty && isPassEmpty) ? "Both" : (isUserEmpty ? "Username" : "Password");
                string requiredMsg = CalendarManager.Translate("PCal_Login_RequiredFields");
                AdminState.FeedbackMessage = $"❌ {requiredMsg}";
                await AdminState.LogEmptyLoginAttemptAsync(Username, coords);

                string targetInputId = isUserEmpty ? "loginUsernameInput" : "loginPasswordInput";
                await FocusLoginInputAsync(targetInputId);
                return;
            }

            bool loginResult = await AdminState.LoginAsync(Username, Password, coords);

            if (loginResult)
            {
                LoginErrorField = string.Empty;
                AdminState.PendingLoginWelcomeUsername = Username!.Trim();
                await AdminState.LoadWorkSettingsAsync();
                NavigationManager.NavigateTo("/admin/panel", forceLoad: false);
            }
            else
            {
                // قرمز کردن کادرها و فوکوس خودکار روی رمز عبور در صورت اشتباه بودن اطلاعات ورود
                LoginErrorField = "Both";
                await FocusLoginInputAsync("loginPasswordInput");
            }
        }
    }
}
