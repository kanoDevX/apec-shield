using System;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExamSessionsNetworksAccommodations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Tests",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: false,
                defaultValue: "Exam");

            migrationBuilder.AddColumn<bool>(
                name: "RequireSession",
                table: "Tests",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "AccommodationMinutes",
                table: "Attempts",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "AwaitingEntry",
                table: "Attempts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ExamSessionId",
                table: "Attempts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasOverride",
                table: "Attempts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsPractice",
                table: "Attempts",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TimeMultiplier",
                table: "Attempts",
                type: "decimal(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.CreateTable(
                name: "ExamSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Room = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    PinSecret = table.Column<byte[]>(type: "varbinary(512)", maxLength: 512, nullable: false),
                    LateJoinCutoffMinutes = table.Column<int>(type: "int", nullable: false),
                    LateJoinTimeMode = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    IsPaused = table.Column<bool>(type: "bit", nullable: false),
                    PausedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExamSessions_AspNetUsers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ExamSessions_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NamedNetworks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CidrsJson = table.Column<string>(type: "varchar(4000)", unicode: false, maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NamedNetworks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StudentAccommodations",
                columns: table => new
                {
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimeMultiplier = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    ExtraMinutes = table.Column<int>(type: "int", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentAccommodations", x => x.StudentId);
                    table.ForeignKey(
                        name: "FK_StudentAccommodations_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StudentAccommodations_AspNetUsers_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TestOverrides",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AvailableFrom = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    AvailableUntil = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    DurationMinutes = table.Column<int>(type: "int", nullable: true),
                    ExtraAttempts = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestOverrides", x => x.Id);
                    table.CheckConstraint("CK_TestOverrides_OneTarget", "([StudentId] IS NULL AND [GroupId] IS NOT NULL) OR ([StudentId] IS NOT NULL AND [GroupId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_TestOverrides_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TestOverrides_AspNetUsers_UpdatedBy",
                        column: x => x.UpdatedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TestOverrides_StudentGroups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "StudentGroups",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TestOverrides_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExamSessionParticipants",
                columns: table => new
                {
                    SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    KickedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExamSessionParticipants", x => new { x.SessionId, x.StudentId });
                    table.ForeignKey(
                        name: "FK_ExamSessionParticipants_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ExamSessionParticipants_ExamSessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "ExamSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TestAllowedNetworks",
                columns: table => new
                {
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NetworkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestAllowedNetworks", x => new { x.TestId, x.NetworkId });
                    table.ForeignKey(
                        name: "FK_TestAllowedNetworks_NamedNetworks_NetworkId",
                        column: x => x.NetworkId,
                        principalTable: "NamedNetworks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TestAllowedNetworks_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Attempts_ExamSessionId",
                table: "Attempts",
                column: "ExamSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamSessionParticipants_StudentId",
                table: "ExamSessionParticipants",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamSessionParticipants_TestId_StudentId",
                table: "ExamSessionParticipants",
                columns: new[] { "TestId", "StudentId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExamSessions_TeacherId",
                table: "ExamSessions",
                column: "TeacherId");

            migrationBuilder.CreateIndex(
                name: "IX_ExamSessions_TestId_Status",
                table: "ExamSessions",
                columns: new[] { "TestId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_NamedNetworks_Name",
                table: "NamedNetworks",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentAccommodations_UpdatedBy",
                table: "StudentAccommodations",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_TestAllowedNetworks_NetworkId",
                table: "TestAllowedNetworks",
                column: "NetworkId");

            migrationBuilder.CreateIndex(
                name: "IX_TestOverrides_GroupId",
                table: "TestOverrides",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_TestOverrides_StudentId",
                table: "TestOverrides",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_TestOverrides_TestId_GroupId",
                table: "TestOverrides",
                columns: new[] { "TestId", "GroupId" },
                unique: true,
                filter: "[GroupId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TestOverrides_TestId_StudentId",
                table: "TestOverrides",
                columns: new[] { "TestId", "StudentId" },
                unique: true,
                filter: "[StudentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TestOverrides_UpdatedBy",
                table: "TestOverrides",
                column: "UpdatedBy");

            migrationBuilder.AddForeignKey(
                name: "FK_Attempts_ExamSessions_ExamSessionId",
                table: "Attempts",
                column: "ExamSessionId",
                principalTable: "ExamSessions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Row-level security for the new tables. See RowLevelSecurityV4.
            foreach (var statement in RowLevelSecurityV4.Up)
            {
                migrationBuilder.Sql(statement);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var statement in RowLevelSecurityV4.Down)
            {
                migrationBuilder.Sql(statement);
            }

            migrationBuilder.DropForeignKey(
                name: "FK_Attempts_ExamSessions_ExamSessionId",
                table: "Attempts");

            migrationBuilder.DropTable(
                name: "ExamSessionParticipants");

            migrationBuilder.DropTable(
                name: "StudentAccommodations");

            migrationBuilder.DropTable(
                name: "TestAllowedNetworks");

            migrationBuilder.DropTable(
                name: "TestOverrides");

            migrationBuilder.DropTable(
                name: "ExamSessions");

            migrationBuilder.DropTable(
                name: "NamedNetworks");

            migrationBuilder.DropIndex(
                name: "IX_Attempts_ExamSessionId",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "RequireSession",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "AccommodationMinutes",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "AwaitingEntry",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "ExamSessionId",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "HasOverride",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "IsPractice",
                table: "Attempts");

            migrationBuilder.DropColumn(
                name: "TimeMultiplier",
                table: "Attempts");
        }
    }
}
