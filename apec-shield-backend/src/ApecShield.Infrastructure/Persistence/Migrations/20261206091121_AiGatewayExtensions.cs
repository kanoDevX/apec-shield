using System;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AiGatewayExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "QuotaUnits",
                table: "AiJobs",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "RequestJson",
                table: "AiJobs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EssaySuggestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SuggestedPoints = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    MaxPoints = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Justification = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    RubricMatchesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 64000, nullable: false),
                    FlagsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    SourceJobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    AcceptedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AcceptedPoints = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EssaySuggestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EssaySuggestions_AiJobs_SourceJobId",
                        column: x => x.SourceJobId,
                        principalTable: "AiJobs",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EssaySuggestions_AspNetUsers_AcceptedBy",
                        column: x => x.AcceptedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EssaySuggestions_Attempts_AttemptId",
                        column: x => x.AttemptId,
                        principalTable: "Attempts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EssaySuggestions_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EssaySuggestions_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QualityReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuesJson = table.Column<string>(type: "nvarchar(max)", maxLength: 64000, nullable: false),
                    IssueCount = table.Column<int>(type: "int", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Language = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: false),
                    ModelUsed = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    SourceJobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QualityReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QualityReports_AiJobs_SourceJobId",
                        column: x => x.SourceJobId,
                        principalTable: "AiJobs",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_QualityReports_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EssaySuggestions_AcceptedBy",
                table: "EssaySuggestions",
                column: "AcceptedBy");

            migrationBuilder.CreateIndex(
                name: "IX_EssaySuggestions_AttemptId",
                table: "EssaySuggestions",
                column: "AttemptId");

            migrationBuilder.CreateIndex(
                name: "IX_EssaySuggestions_QuestionId",
                table: "EssaySuggestions",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_EssaySuggestions_SourceJobId",
                table: "EssaySuggestions",
                column: "SourceJobId");

            migrationBuilder.CreateIndex(
                name: "IX_EssaySuggestions_TestId_QuestionId",
                table: "EssaySuggestions",
                columns: new[] { "TestId", "QuestionId" });

            migrationBuilder.CreateIndex(
                name: "IX_QualityReports_SourceJobId",
                table: "QualityReports",
                column: "SourceJobId");

            migrationBuilder.CreateIndex(
                name: "IX_QualityReports_TestId_CreatedAt",
                table: "QualityReports",
                columns: new[] { "TestId", "CreatedAt" });

            // Quality reports and essay suggestions in row-level security. See RowLevelSecurityV7.
            foreach (var statement in RowLevelSecurityV7.Up)
            {
                migrationBuilder.Sql(statement);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var statement in RowLevelSecurityV7.Down)
            {
                migrationBuilder.Sql(statement);
            }

            migrationBuilder.DropTable(
                name: "EssaySuggestions");

            migrationBuilder.DropTable(
                name: "QualityReports");

            migrationBuilder.DropColumn(
                name: "QuotaUnits",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "RequestJson",
                table: "AiJobs");
        }
    }
}
