using System;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LegalPrivacyCompliance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ConsentRecords_UserId_PolicyVersion",
                table: "ConsentRecords");

            migrationBuilder.RenameColumn(
                name: "Body",
                table: "LegalDocuments",
                newName: "BodyMarkdown");

            migrationBuilder.AlterColumn<Guid>(
                name: "UpdatedBy",
                table: "LegalDocuments",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AddColumn<bool>(
                name: "IsTemplate",
                table: "LegalDocuments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublishedAt",
                table: "LegalDocuments",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PublishedBy",
                table: "LegalDocuments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DueAt",
                table: "DataRequests",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "RequestNote",
                table: "DataRequests",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "ConsentRecords",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: false,
                defaultValue: "Privacy");

            migrationBuilder.AddColumn<bool>(
                name: "GuardianConsentOnFile",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsMinor",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "GuardianConsents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsentOnFile = table.Column<bool>(type: "bit", nullable: false),
                    DocumentRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RecordedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    RevokeReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuardianConsents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuardianConsents_AspNetUsers_RecordedBy",
                        column: x => x.RecordedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GuardianConsents_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConsentRecords_UserId_Kind_PolicyVersion",
                table: "ConsentRecords",
                columns: new[] { "UserId", "Kind", "PolicyVersion" });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_IsMinor_GuardianConsentOnFile",
                table: "AspNetUsers",
                columns: new[] { "IsMinor", "GuardianConsentOnFile" },
                filter: "[IsMinor] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_GuardianConsents_RecordedBy",
                table: "GuardianConsents",
                column: "RecordedBy");

            migrationBuilder.CreateIndex(
                name: "IX_GuardianConsents_StudentId",
                table: "GuardianConsents",
                column: "StudentId",
                unique: true);

            // Existing rows: open requests are due when they were made; a privacy version already in force or accepted
            // counts as published (and so stays frozen).
            migrationBuilder.Sql("UPDATE [dbo].[DataRequests] SET [DueAt] = [RequestedAt];");
            migrationBuilder.Sql("""
                UPDATE d SET d.[PublishedAt] = d.[UpdatedAt], d.[PublishedBy] = d.[UpdatedBy]
                FROM [dbo].[LegalDocuments] AS d
                WHERE d.[Kind] = 'Privacy' AND (
                    EXISTS (SELECT 1 FROM [dbo].[ConsentRecords] AS c WHERE c.[PolicyVersion] = d.[Version])
                    OR EXISTS (SELECT 1 FROM [dbo].[SystemSettings] AS s
                               WHERE s.[Key] = 'Privacy.PolicyVersion' AND s.[Value] = CAST(d.[Version] AS nvarchar(20))));
                """);

            // Guardian consents in row-level security. See RowLevelSecurityV8.
            foreach (var statement in RowLevelSecurityV8.Up)
            {
                migrationBuilder.Sql(statement);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var statement in RowLevelSecurityV8.Down)
            {
                migrationBuilder.Sql(statement);
            }

            migrationBuilder.DropTable(
                name: "GuardianConsents");

            migrationBuilder.DropIndex(
                name: "IX_ConsentRecords_UserId_Kind_PolicyVersion",
                table: "ConsentRecords");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_IsMinor_GuardianConsentOnFile",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IsTemplate",
                table: "LegalDocuments");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "LegalDocuments");

            migrationBuilder.DropColumn(
                name: "PublishedBy",
                table: "LegalDocuments");

            migrationBuilder.DropColumn(
                name: "DueAt",
                table: "DataRequests");

            migrationBuilder.DropColumn(
                name: "RequestNote",
                table: "DataRequests");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "ConsentRecords");

            migrationBuilder.DropColumn(
                name: "GuardianConsentOnFile",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IsMinor",
                table: "AspNetUsers");

            migrationBuilder.RenameColumn(
                name: "BodyMarkdown",
                table: "LegalDocuments",
                newName: "Body");

            migrationBuilder.AlterColumn<Guid>(
                name: "UpdatedBy",
                table: "LegalDocuments",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConsentRecords_UserId_PolicyVersion",
                table: "ConsentRecords",
                columns: new[] { "UserId", "PolicyVersion" });
        }
    }
}
