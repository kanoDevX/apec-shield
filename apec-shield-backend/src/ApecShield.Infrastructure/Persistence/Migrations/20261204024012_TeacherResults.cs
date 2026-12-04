using System;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TeacherResults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TeacherNote",
                table: "IntegrityReports",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ManuallyGraded",
                table: "AttemptQuestions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TestStudentOverrides",
                columns: table => new
                {
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraAttemptsGranted = table.Column<int>(type: "int", nullable: false),
                    ExtraMinutes = table.Column<int>(type: "int", nullable: false),
                    AvailableUntil = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestStudentOverrides", x => new { x.TestId, x.StudentId });
                    table.ForeignKey(
                        name: "FK_TestStudentOverrides_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TestStudentOverrides_AspNetUsers_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TestStudentOverrides_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TestStudentOverrides_StudentId",
                table: "TestStudentOverrides",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_TestStudentOverrides_UpdatedBy",
                table: "TestStudentOverrides",
                column: "UpdatedBy");

            // Row-level security for the new table. See RowLevelSecurityV2.
            foreach (var statement in RowLevelSecurityV2.Up)
            {
                migrationBuilder.Sql(statement);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var statement in RowLevelSecurityV2.Down)
            {
                migrationBuilder.Sql(statement);
            }

            migrationBuilder.DropTable(
                name: "TestStudentOverrides");

            migrationBuilder.DropColumn(
                name: "TeacherNote",
                table: "IntegrityReports");

            migrationBuilder.DropColumn(
                name: "ManuallyGraded",
                table: "AttemptQuestions");
        }
    }
}
