using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMarksResultsAndPromotion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Descriptor",
                table: "GradeRecords",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProposedMarksJson",
                table: "GradeChangeRequests",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AssessmentComponents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CourseId = table.Column<Guid>(type: "uuid", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    MaxScore = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentComponents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssessmentComponents_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AssessmentComponents_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResultSheets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uuid", nullable: true),
                    AcademicCalendarYearId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    SubmittedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    SubmittedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ApprovedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReturnNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResultSheets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ResultSheets_AcademicCalendarYears_AcademicCalendarYearId",
                        column: x => x.AcademicCalendarYearId,
                        principalTable: "AcademicCalendarYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResultSheets_ClassGroups_ClassGroupId",
                        column: x => x.ClassGroupId,
                        principalTable: "ClassGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ResultSheets_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TermResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    SemesterId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    Average = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Rank = table.Column<int>(type: "integer", nullable: true),
                    RankedOutOf = table.Column<int>(type: "integer", nullable: false),
                    SubjectCount = table.Column<int>(type: "integer", nullable: false),
                    DaysAbsent = table.Column<int>(type: "integer", nullable: false),
                    Conduct = table.Column<int>(type: "integer", nullable: true),
                    Comment = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TermResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TermResults_ClassGroups_ClassGroupId",
                        column: x => x.ClassGroupId,
                        principalTable: "ClassGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TermResults_Semesters_SemesterId",
                        column: x => x.SemesterId,
                        principalTable: "Semesters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TermResults_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "YearResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StudentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AcademicCalendarYearId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClassGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProgramId = table.Column<Guid>(type: "uuid", nullable: false),
                    Average = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    ProposedDecision = table.Column<int>(type: "integer", nullable: false),
                    Decision = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    ApprovedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NextProgramId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YearResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_YearResults_AcademicCalendarYears_AcademicCalendarYearId",
                        column: x => x.AcademicCalendarYearId,
                        principalTable: "AcademicCalendarYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YearResults_ClassGroups_ClassGroupId",
                        column: x => x.ClassGroupId,
                        principalTable: "ClassGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YearResults_Programs_NextProgramId",
                        column: x => x.NextProgramId,
                        principalTable: "Programs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YearResults_Programs_ProgramId",
                        column: x => x.ProgramId,
                        principalTable: "Programs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YearResults_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AssessmentScores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GradeRecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssessmentComponentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Score = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    EnteredByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssessmentScores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AssessmentScores_AssessmentComponents_AssessmentComponentId",
                        column: x => x.AssessmentComponentId,
                        principalTable: "AssessmentComponents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AssessmentScores_GradeRecords_GradeRecordId",
                        column: x => x.GradeRecordId,
                        principalTable: "GradeRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentComponents_CourseId_SemesterId_Name",
                table: "AssessmentComponents",
                columns: new[] { "CourseId", "SemesterId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentComponents_SemesterId",
                table: "AssessmentComponents",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentScores_AssessmentComponentId",
                table: "AssessmentScores",
                column: "AssessmentComponentId");

            migrationBuilder.CreateIndex(
                name: "IX_AssessmentScores_GradeRecordId_AssessmentComponentId",
                table: "AssessmentScores",
                columns: new[] { "GradeRecordId", "AssessmentComponentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResultSheets_AcademicCalendarYearId",
                table: "ResultSheets",
                column: "AcademicCalendarYearId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultSheets_ClassGroupId_Kind",
                table: "ResultSheets",
                columns: new[] { "ClassGroupId", "Kind" },
                unique: true,
                filter: "\"Kind\" = 2");

            migrationBuilder.CreateIndex(
                name: "IX_ResultSheets_ClassGroupId_SemesterId",
                table: "ResultSheets",
                columns: new[] { "ClassGroupId", "SemesterId" },
                unique: true,
                filter: "\"SemesterId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ResultSheets_SemesterId",
                table: "ResultSheets",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_ResultSheets_Status",
                table: "ResultSheets",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_TermResults_ClassGroupId_SemesterId",
                table: "TermResults",
                columns: new[] { "ClassGroupId", "SemesterId" });

            migrationBuilder.CreateIndex(
                name: "IX_TermResults_SemesterId",
                table: "TermResults",
                column: "SemesterId");

            migrationBuilder.CreateIndex(
                name: "IX_TermResults_StudentId_SemesterId",
                table: "TermResults",
                columns: new[] { "StudentId", "SemesterId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_YearResults_AcademicCalendarYearId",
                table: "YearResults",
                column: "AcademicCalendarYearId");

            migrationBuilder.CreateIndex(
                name: "IX_YearResults_ClassGroupId",
                table: "YearResults",
                column: "ClassGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_YearResults_NextProgramId",
                table: "YearResults",
                column: "NextProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_YearResults_ProgramId",
                table: "YearResults",
                column: "ProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_YearResults_StudentId_AcademicCalendarYearId",
                table: "YearResults",
                columns: new[] { "StudentId", "AcademicCalendarYearId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AssessmentScores");

            migrationBuilder.DropTable(
                name: "ResultSheets");

            migrationBuilder.DropTable(
                name: "TermResults");

            migrationBuilder.DropTable(
                name: "YearResults");

            migrationBuilder.DropTable(
                name: "AssessmentComponents");

            migrationBuilder.DropColumn(
                name: "Descriptor",
                table: "GradeRecords");

            migrationBuilder.DropColumn(
                name: "ProposedMarksJson",
                table: "GradeChangeRequests");
        }
    }
}
