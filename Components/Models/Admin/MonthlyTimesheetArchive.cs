using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace sqlite_web.Components.Models
{
    // جدول سند قطعی کارکرد ماهانه (یکتا به ازای هر کارمند در هر سال و ماه با قابلیت ویرایش همان سند)
    public class MonthlyTimesheetArchive
    {
        [Key]
        public int Id { get; set; }

        public int EmployeeId { get; set; }
        [ForeignKey("EmployeeId")]
        public Employee? Employee { get; set; }

        public int TargetYear { get; set; }
        public int TargetMonth { get; set; }
        [MaxLength(20)]
        public string CalendarType { get; set; } = "Persian";

        // خلاصه کارکرد قطعی قفل‌شده در سند ماه
        public int TotalRegularMinutes { get; set; }
        public int TotalOvertimeMinutes { get; set; }
        public int TotalDeductionMinutes { get; set; }
        public int WorkedDaysCount { get; set; }
        public int ExpectedWorkingDaysCount { get; set; }
        public int AbsentDaysCount { get; set; }

        // آرشیو JSON ریز روزهای ماه (تعطیلات، مرخصی‌ها و ساعات روزانه) جهت مصون ماندن از تغییرات آینده قوانین
        public string FrozenDailySnapshotJson { get; set; } = "[]";

        [MaxLength(500)]
        public string? ArchiveNote { get; set; }

        public int? ApprovedByAdminId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
