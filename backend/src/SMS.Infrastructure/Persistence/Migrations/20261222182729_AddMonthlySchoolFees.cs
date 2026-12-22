using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMonthlySchoolFees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "BillingMonth",
                table: "StudentInvoices",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BillingProgramId",
                table: "StudentInvoices",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Basis",
                table: "FeeStructures",
                type: "integer",
                nullable: false,
                defaultValue: 1); // Existing fee structures are per-credit (FeeBasis.PerCredit).

            migrationBuilder.AddColumn<decimal>(
                name: "MonthlyFeeAmount",
                table: "FeeStructures",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MonthlyFeeCurrency",
                table: "FeeStructures",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "ETB");

            migrationBuilder.CreateIndex(
                name: "IX_StudentInvoices_StudentId_BillingMonth",
                table: "StudentInvoices",
                columns: new[] { "StudentId", "BillingMonth" },
                unique: true,
                filter: "\"BillingMonth\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_StudentInvoices_StudentId_BillingMonth",
                table: "StudentInvoices");

            migrationBuilder.DropColumn(
                name: "BillingMonth",
                table: "StudentInvoices");

            migrationBuilder.DropColumn(
                name: "BillingProgramId",
                table: "StudentInvoices");

            migrationBuilder.DropColumn(
                name: "Basis",
                table: "FeeStructures");

            migrationBuilder.DropColumn(
                name: "MonthlyFeeAmount",
                table: "FeeStructures");

            migrationBuilder.DropColumn(
                name: "MonthlyFeeCurrency",
                table: "FeeStructures");
        }
    }
}
