using System;

namespace sqlite_web.Components.Models
{
    // مدل ذخیره وضعیت نهایی و اصلاحات دستی کارکرد روزانه هر کارمند در ماهنامه سرور
    public class DailyWorkSummary
    {
        public int Id { get; set; }
        public int EmployeeId { get; set; }
        public Employee? Employee { get; set; }

        // تاریخ روز به فرمت میلادی (مثال: 2026-11-30)
        public DateTime WorkDate { get; set; }

        // دقایق نهایی ثبت‌شده برای ساعت موظفی و اضافه کاری آن روز
        public int FinalRegularMinutes { get; set; }
        public int FinalOvertimeMinutes { get; set; }

        // تعیین اینکه آیا این روز به صورت دستی توسط ادمین تعیین یا اصلاح شده است
        public bool IsManuallyOverridden { get; set; } = false;

        // یادداشت یا توضیح ادمین برای این روز (اختیاری)
        public string? AdminNote { get; set; }

        // شناسه ادمین ثبت‌کننده و زمان آخرین تغییر
        public int? ModifiedByAdminId { get; set; }
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        // نوع وضعیت ثبت‌شده توسط ادمین:
        // "Normal" = عادی / دستی | "PaidLeave" = مرخصی با حقوق | "SickLeave" = مرخصی استعلاجی پزشکی | "UnpaidLeave" = مرخصی بدون حقوق (کسر معادل یک روز موظفی)
        public string DayStatusType { get; set; } = "Normal";

    }
}
