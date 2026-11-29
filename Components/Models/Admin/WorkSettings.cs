using System;

namespace sqlite_web.Components.Models.Admin
{
    /// <summary>
    /// مدل دیتابیس ذخیره پویا و متمرکز قوانین کاری و پارامترهای محاسباتی سیستم
    /// </summary>
    public class WorkSettings
    {
        public int Id { get; set; }

        // ساعت شروع و پایان موظفی (مثال: 07:00 و 17:30)
        public string RegularStartTime { get; set; } = "07:00";
        public string RegularEndTime { get; set; } = "17:30";

        // روزهای تعطیل هفته که به صورت کاملاً اضافه کاری محاسبه می‌شوند (با کاما تفکیک می‌شوند: "Saturday,Sunday")
        public string OffDaysOfWeek { get; set; } = "Saturday,Sunday";

        // آستانه دقیقه جهت انتقال اضافه کاری به موظفی (پیش‌فرض ۱۵ دقیقه)
        public int DeficitThresholdMinutes { get; set; } = 15;

        // تعیین وضعیت فعال بودن خروج خودکار سیستم برای ترددهای ناقص همان روز
        public bool ApplyAutoLogout { get; set; } = true;

        // ساعت دقیق خروج خودکار سیستم در صورت تایید ادمین (پیش‌فرض "23:59")
        public string AutoLogoutTime { get; set; } = "23:59";
        // فعال یا غیرفعال بودن محاسبه اضافه کاری در کارنامه پرسنل (در صورت غیرفعال بودن، تهاتر نیز اعمال نمی‌شود)
        public bool EnableOvertimeCalculation { get; set; } = true;
        // لیست تاریخ‌های تعطیل خاص به فرمت میلادی جداشده با کاما (مثال: "2026-03-21,2026-06-15") جهت احتساب ۱۰۰٪ اضافه کاری
        public string SpecialHolidays { get; set; } = string.Empty;

    }
}
