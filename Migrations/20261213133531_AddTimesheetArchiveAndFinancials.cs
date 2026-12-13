using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace sqlite_web.Migrations
{
    /// <inheritdoc />
    public partial class AddTimesheetArchiveAndFinancials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MonthlyTimesheetArchives",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EmployeeId = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetYear = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetMonth = table.Column<int>(type: "INTEGER", nullable: false),
                    CalendarType = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    TotalRegularMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalOvertimeMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalDeductionMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    WorkedDaysCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ExpectedWorkingDaysCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AbsentDaysCount = table.Column<int>(type: "INTEGER", nullable: false),
                    FrozenDailySnapshotJson = table.Column<string>(type: "TEXT", nullable: false),
                    ArchiveNote = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    ApprovedByAdminId = table.Column<int>(type: "INTEGER", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyTimesheetArchives", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MonthlyTimesheetArchives_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeFinancialTransactions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EmployeeId = table.Column<int>(type: "INTEGER", nullable: false),
                    TimesheetArchiveId = table.Column<int>(type: "INTEGER", nullable: true),
                    TargetYear = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetMonth = table.Column<int>(type: "INTEGER", nullable: false),
                    TransactionType = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    RemainingDebtAfter = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    CreatedByAdminId = table.Column<int>(type: "INTEGER", nullable: true),
                    TransactionDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeFinancialTransactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeFinancialTransactions_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EmployeeFinancialTransactions_MonthlyTimesheetArchives_TimesheetArchiveId",
                        column: x => x.TimesheetArchiveId,
                        principalTable: "MonthlyTimesheetArchives",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeFinancialTransactions_EmployeeId",
                table: "EmployeeFinancialTransactions",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeFinancialTransactions_TimesheetArchiveId",
                table: "EmployeeFinancialTransactions",
                column: "TimesheetArchiveId");

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyTimesheetArchives_EmployeeId_TargetYear_TargetMonth_CalendarType",
                table: "MonthlyTimesheetArchives",
                columns: new[] { "EmployeeId", "TargetYear", "TargetMonth", "CalendarType" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeeFinancialTransactions");

            migrationBuilder.DropTable(
                name: "MonthlyTimesheetArchives");
        }
    }
}
