using System;
using ApecShield.Domain.Academic;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GradebookAppealsDocumentsCoTeachers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AppealWindowDays",
                table: "Tests",
                type: "int",
                nullable: false,
                defaultValue: 3);

            migrationBuilder.AddColumn<Guid>(
                name: "GradingScaleId",
                table: "Modules",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SemesterId",
                table: "Modules",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: AcademicDefaults.SemesterId); // existing modules join the seeded current semester

            migrationBuilder.CreateTable(
                name: "AcademicYears",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademicYears", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Appeals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Reply = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ResolvedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    PointsBefore = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    PointsAfter = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Appeals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Appeals_AspNetUsers_ResolvedBy",
                        column: x => x.ResolvedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Appeals_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Appeals_Attempts_AttemptId",
                        column: x => x.AttemptId,
                        principalTable: "Attempts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Appeals_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "GradeAdjustments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdjustedPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    Comment = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AdjustedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradeAdjustments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GradeAdjustments_AspNetUsers_AdjustedBy",
                        column: x => x.AdjustedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GradeAdjustments_AspNetUsers_StudentId",
                        column: x => x.StudentId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_GradeAdjustments_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "Modules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GradebookItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Weight = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    Aggregation = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    GradesPublishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    PublishedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradebookItems", x => x.Id);
                    table.CheckConstraint("CK_GradebookItems_Weight", "[Weight] >= 0 AND [Weight] <= 100");
                    table.ForeignKey(
                        name: "FK_GradebookItems_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "Modules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GradebookItems_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "GradingScales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BandsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GradingScales", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IssuedDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Number = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    ModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttemptId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Language = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    IssuedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IssuedDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IssuedDocuments_AspNetUsers_IssuedBy",
                        column: x => x.IssuedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_IssuedDocuments_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "Modules",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ModuleCollaborators",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ModuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    AddedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModuleCollaborators", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModuleCollaborators_AspNetUsers_AddedBy",
                        column: x => x.AddedBy,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ModuleCollaborators_AspNetUsers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModuleCollaborators_Modules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "Modules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Semesters",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcademicYearId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Term = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    StartsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    EndsOn = table.Column<DateOnly>(type: "date", nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    ArchivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Semesters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Semesters_AcademicYears_AcademicYearId",
                        column: x => x.AcademicYearId,
                        principalTable: "AcademicYears",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "AcademicYears",
                columns: new[] { "Id", "CreatedAt", "EndsOn", "Name", "StartsOn", "UpdatedAt" },
                values: new object[] { new Guid("6f3c2b1a-0d4e-4b7a-9c58-2e1f00a1b301"), new DateTimeOffset(new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2027, 6, 30), "2026–2027", new DateOnly(2026, 9, 1), null });

            migrationBuilder.InsertData(
                table: "GradingScales",
                columns: new[] { "Id", "BandsJson", "CreatedAt", "IsDefault", "Name", "UpdatedAt" },
                values: new object[] { new Guid("6f3c2b1a-0d4e-4b7a-9c58-2e1f00a1b303"), "[{\"minPercent\":95,\"letter\":\"A\",\"gpa\":4.00,\"traditional\":5},{\"minPercent\":90,\"letter\":\"A\\u2212\",\"gpa\":3.67,\"traditional\":5},{\"minPercent\":85,\"letter\":\"B\\u002B\",\"gpa\":3.33,\"traditional\":4},{\"minPercent\":80,\"letter\":\"B\",\"gpa\":3.00,\"traditional\":4},{\"minPercent\":75,\"letter\":\"B\\u2212\",\"gpa\":2.67,\"traditional\":4},{\"minPercent\":70,\"letter\":\"C\\u002B\",\"gpa\":2.33,\"traditional\":3},{\"minPercent\":65,\"letter\":\"C\",\"gpa\":2.00,\"traditional\":3},{\"minPercent\":60,\"letter\":\"C\\u2212\",\"gpa\":1.67,\"traditional\":3},{\"minPercent\":55,\"letter\":\"D\\u002B\",\"gpa\":1.33,\"traditional\":3},{\"minPercent\":50,\"letter\":\"D\",\"gpa\":1.00,\"traditional\":3},{\"minPercent\":0,\"letter\":\"F\",\"gpa\":0.00,\"traditional\":2}]", new DateTimeOffset(new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Kazakhstan credit scale", null });

            migrationBuilder.InsertData(
                table: "Semesters",
                columns: new[] { "Id", "AcademicYearId", "ArchivedAt", "CreatedAt", "EndsOn", "IsArchived", "Name", "StartsOn", "Term", "UpdatedAt" },
                values: new object[] { new Guid("6f3c2b1a-0d4e-4b7a-9c58-2e1f00a1b302"), new Guid("6f3c2b1a-0d4e-4b7a-9c58-2e1f00a1b301"), null, new DateTimeOffset(new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateOnly(2027, 1, 31), false, "Autumn 2026", new DateOnly(2026, 9, 1), "Autumn", null });

            migrationBuilder.CreateIndex(
                name: "IX_Modules_GradingScaleId",
                table: "Modules",
                column: "GradingScaleId");

            migrationBuilder.CreateIndex(
                name: "IX_Modules_SemesterId_IsArchived",
                table: "Modules",
                columns: new[] { "SemesterId", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "IX_AcademicYears_Name",
                table: "AcademicYears",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Appeals_ResolvedBy",
                table: "Appeals",
                column: "ResolvedBy");

            migrationBuilder.CreateIndex(
                name: "IX_Appeals_StudentId",
                table: "Appeals",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_Appeals_TestId_Status",
                table: "Appeals",
                columns: new[] { "TestId", "Status" });

            migrationBuilder.CreateIndex(
                name: "UX_Appeals_AttemptId_QuestionId_Open",
                table: "Appeals",
                columns: new[] { "AttemptId", "QuestionId" },
                unique: true,
                filter: "[Status] = 'Open'");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAdjustments_AdjustedBy",
                table: "GradeAdjustments",
                column: "AdjustedBy");

            migrationBuilder.CreateIndex(
                name: "IX_GradeAdjustments_ModuleId_StudentId",
                table: "GradeAdjustments",
                columns: new[] { "ModuleId", "StudentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradeAdjustments_StudentId",
                table: "GradeAdjustments",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_GradebookItems_ModuleId_TestId",
                table: "GradebookItems",
                columns: new[] { "ModuleId", "TestId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GradebookItems_TestId",
                table: "GradebookItems",
                column: "TestId");

            migrationBuilder.CreateIndex(
                name: "IX_GradingScales_IsDefault",
                table: "GradingScales",
                column: "IsDefault",
                unique: true,
                filter: "[IsDefault] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_GradingScales_Name",
                table: "GradingScales",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IssuedDocuments_ExpiresAt",
                table: "IssuedDocuments",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_IssuedDocuments_IssuedBy",
                table: "IssuedDocuments",
                column: "IssuedBy");

            migrationBuilder.CreateIndex(
                name: "IX_IssuedDocuments_ModuleId_IssuedAt",
                table: "IssuedDocuments",
                columns: new[] { "ModuleId", "IssuedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_IssuedDocuments_Number",
                table: "IssuedDocuments",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModuleCollaborators_AddedBy",
                table: "ModuleCollaborators",
                column: "AddedBy");

            migrationBuilder.CreateIndex(
                name: "IX_ModuleCollaborators_ModuleId_TeacherId",
                table: "ModuleCollaborators",
                columns: new[] { "ModuleId", "TeacherId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModuleCollaborators_TeacherId_Role",
                table: "ModuleCollaborators",
                columns: new[] { "TeacherId", "Role" });

            migrationBuilder.CreateIndex(
                name: "IX_Semesters_AcademicYearId_Name",
                table: "Semesters",
                columns: new[] { "AcademicYearId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Semesters_StartsOn_EndsOn",
                table: "Semesters",
                columns: new[] { "StartsOn", "EndsOn" });

            migrationBuilder.AddForeignKey(
                name: "FK_Modules_GradingScales_GradingScaleId",
                table: "Modules",
                column: "GradingScaleId",
                principalTable: "GradingScales",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Modules_Semesters_SemesterId",
                table: "Modules",
                column: "SemesterId",
                principalTable: "Semesters",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Co-teachers and the new tables in row-level security. See RowLevelSecurityV5.
            foreach (var statement in RowLevelSecurityV5.Up)
            {
                migrationBuilder.Sql(statement);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var statement in RowLevelSecurityV5.Down)
            {
                migrationBuilder.Sql(statement);
            }

            migrationBuilder.DropForeignKey(
                name: "FK_Modules_GradingScales_GradingScaleId",
                table: "Modules");

            migrationBuilder.DropForeignKey(
                name: "FK_Modules_Semesters_SemesterId",
                table: "Modules");

            migrationBuilder.DropTable(
                name: "Appeals");

            migrationBuilder.DropTable(
                name: "GradeAdjustments");

            migrationBuilder.DropTable(
                name: "GradebookItems");

            migrationBuilder.DropTable(
                name: "GradingScales");

            migrationBuilder.DropTable(
                name: "IssuedDocuments");

            migrationBuilder.DropTable(
                name: "ModuleCollaborators");

            migrationBuilder.DropTable(
                name: "Semesters");

            migrationBuilder.DropTable(
                name: "AcademicYears");

            migrationBuilder.DropIndex(
                name: "IX_Modules_GradingScaleId",
                table: "Modules");

            migrationBuilder.DropIndex(
                name: "IX_Modules_SemesterId_IsArchived",
                table: "Modules");

            migrationBuilder.DropColumn(
                name: "AppealWindowDays",
                table: "Tests");

            migrationBuilder.DropColumn(
                name: "GradingScaleId",
                table: "Modules");

            migrationBuilder.DropColumn(
                name: "SemesterId",
                table: "Modules");
        }
    }
}
