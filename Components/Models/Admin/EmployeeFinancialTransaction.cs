using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace sqlite_web.Components.Models
{
    // نوع تراکنش مالی در حساب کارمند
    public enum FinancialTransactionType
    {
        AdvanceTaken = 1,       // دریافت مساعده / پیش‌پرداخت (افزایش بدهی کارمند به شرکت)
        CompanyLoan = 2,        // دریافت وام / ایجاد بدهی به شرکت (افزایش بدهی کارمند)
        DebtRepayment = 3,      // بازپرداخت یا کسر از بدهی/مساعده در ماه (کاهش بدهی کارمند)
        MonthlySalaryPaid = 4   // ثبت پرداخت حقوق قطعی ماهانه
    }

    // جدول تراکنش‌های مالی، مساعده، بدهی به شرکت و پرداخت حقوق پرسنل
    public class EmployeeFinancialTransaction
    {
        [Key]
        public int Id { get; set; }

        public int EmployeeId { get; set; }
        [ForeignKey("EmployeeId")]
        public Employee? Employee { get; set; }

        // اتصال اختیاری به سند کارکرد ماهانه در صورت تسویه هم‌زمان با بستن ماهنامه
        public int? TimesheetArchiveId { get; set; }
        [ForeignKey("TimesheetArchiveId")]
        public MonthlyTimesheetArchive? TimesheetArchive { get; set; }

        // سال و ماه مالی مرتبط
        public int TargetYear { get; set; }
        public int TargetMonth { get; set; }

        public FinancialTransactionType TransactionType { get; set; }

        // مبلغ تراکنش (مثلاً مبلغ حقوق، مبلغ مساعده دریافتی یا مبلغ کسرشده از بدهی)
        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        // مانده کل بدهی کارمند به شرکت پس از این تراکنش
        [Column(TypeName = "decimal(18,2)")]
        public decimal RemainingDebtAfter { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public int? CreatedByAdminId { get; set; }
        public DateTime TransactionDate { get; set; } = DateTime.Now;
    }
}
