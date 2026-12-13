using Microsoft.EntityFrameworkCore;
using sqlite_web.Components.Models;
using sqlite_web.Components.Models.Admin;

namespace sqlite_web
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
        // جدول کارمندان
        public DbSet<Employee> Employees { get; set; } = default!;
        //کلاس ورود و خروج
        public DbSet<Attendance> Attendances { get; set; } = default!;
        //ادمین ها
        public DbSet<AdminUser> Admins { get; set; } = default!;
        // تنظیمات ساعات و روزهای کاری
        public DbSet<WorkSettings> WorkSettings { get; set; } = default!;
        // جدول تاریخچه آرشیو فیزیکی تغییرات ادمین ها (Audit Log)
        public DbSet<AttendanceEditLog> AttendanceEditLogs { get; set; } = default!;
        //اعلانات جاری نمایش داده شده و ثبت تغییرات جاری سیستم
        public DbSet<AdminNotificationLog> AdminNotificationLogs { get; set; }
        public DbSet<PersonnelCategory> PersonelCategorys { get; set; }
        public DbSet<AllowedLocation> AllowedLocations { get; set; }
        public DbSet<DailyWorkSummary> DailyWorkSummaries { get; set; }
        // جدول اسناد قطعی کارکرد ماهانه پرسنل (یکتا برای هر ماه)
        public DbSet<MonthlyTimesheetArchive> MonthlyTimesheetArchives { get; set; } = default!;

        // جدول تراکنش‌های مالی، مساعده، بدهی و پرداخت حقوق پرسنل
        public DbSet<EmployeeFinancialTransaction> EmployeeFinancialTransactions { get; set; } = default!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // تضمین ثبت فقط یک سند کارکرد قطعی به ازای هر کارمند در هر سال، ماه و تقویم
            modelBuilder.Entity<MonthlyTimesheetArchive>()
                .HasIndex(a => new { a.EmployeeId, a.TargetYear, a.TargetMonth, a.CalendarType })
                .IsUnique();
        }

    }
}
