using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AiGateway : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AiJobs_Status",
                table: "AiJobs");

            migrationBuilder.AddColumn<Guid>(
                name: "SourceJobId",
                table: "IntegrityReports",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DispatchAttempts",
                table: "AiJobs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DispatchedAt",
                table: "AiJobs",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsAutomatic",
                table: "AiJobs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Language",
                table: "AiJobs",
                type: "varchar(2)",
                unicode: false,
                maxLength: 2,
                nullable: false,
                defaultValue: "En"); // existing jobs predate per-job languages

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NextDispatchAt",
                table: "AiJobs",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParametersJson",
                table: "AiJobs",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PseudonymMapJson",
                table: "AiJobs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetId",
                table: "AiJobs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntegrityReports_SourceJobId",
                table: "IntegrityReports",
                column: "SourceJobId");

            migrationBuilder.CreateIndex(
                name: "IX_AiJobs_Status_NextDispatchAt",
                table: "AiJobs",
                columns: new[] { "Status", "NextDispatchAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AiJobs_TargetId_Type",
                table: "AiJobs",
                columns: new[] { "TargetId", "Type" });

            migrationBuilder.CreateIndex(
                name: "UX_AiJobs_PendingTarget",
                table: "AiJobs",
                columns: new[] { "Type", "TargetId" },
                unique: true,
                filter: "[TargetId] IS NOT NULL AND [Status] IN ('Queued', 'Processing')");

            migrationBuilder.AddForeignKey(
                name: "FK_IntegrityReports_AiJobs_SourceJobId",
                table: "IntegrityReports",
                column: "SourceJobId",
                principalTable: "AiJobs",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_IntegrityReports_AiJobs_SourceJobId",
                table: "IntegrityReports");

            migrationBuilder.DropIndex(
                name: "IX_IntegrityReports_SourceJobId",
                table: "IntegrityReports");

            migrationBuilder.DropIndex(
                name: "IX_AiJobs_Status_NextDispatchAt",
                table: "AiJobs");

            migrationBuilder.DropIndex(
                name: "IX_AiJobs_TargetId_Type",
                table: "AiJobs");

            migrationBuilder.DropIndex(
                name: "UX_AiJobs_PendingTarget",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "SourceJobId",
                table: "IntegrityReports");

            migrationBuilder.DropColumn(
                name: "DispatchAttempts",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "DispatchedAt",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "IsAutomatic",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "Language",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "NextDispatchAt",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "ParametersJson",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "PseudonymMapJson",
                table: "AiJobs");

            migrationBuilder.DropColumn(
                name: "TargetId",
                table: "AiJobs");

            migrationBuilder.CreateIndex(
                name: "IX_AiJobs_Status",
                table: "AiJobs",
                column: "Status");
        }
    }
}
