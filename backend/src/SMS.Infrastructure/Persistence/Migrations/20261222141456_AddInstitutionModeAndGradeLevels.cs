using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInstitutionModeAndGradeLevels : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GradeOrder",
                table: "Programs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "Programs",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "Stage",
                table: "Programs",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InstitutionSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SchoolName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PupilSignInFromGrade = table.Column<int>(type: "integer", nullable: false),
                    PromotionPassMark = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    ShowClassRank = table.Column<bool>(type: "boolean", nullable: false),
                    HoldReportCardForUnpaidFees = table.Column<bool>(type: "boolean", nullable: false),
                    ShowEthiopianCalendar = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstitutionSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Programs_GradeOrder",
                table: "Programs",
                column: "GradeOrder",
                unique: true,
                filter: "\"GradeOrder\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InstitutionSettings");

            migrationBuilder.DropIndex(
                name: "IX_Programs_GradeOrder",
                table: "Programs");

            migrationBuilder.DropColumn(
                name: "GradeOrder",
                table: "Programs");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Programs");

            migrationBuilder.DropColumn(
                name: "Stage",
                table: "Programs");
        }
    }
}
