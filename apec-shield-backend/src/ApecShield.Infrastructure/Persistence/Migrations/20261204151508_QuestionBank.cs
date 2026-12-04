using System;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QuestionBank : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BankQuestionId",
                table: "Questions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BankQuestionVersionId",
                table: "Questions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BankVersionNo",
                table: "Questions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DrawRuleId",
                table: "Questions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "QuestionVersionId",
                table: "AttemptQuestions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QuestionBankCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerTeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Path = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    Depth = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionBankCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_QuestionBankCategories_AspNetUsers_OwnerTeacherId",
                        column: x => x.OwnerTeacherId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_QuestionBankCategories_QuestionBankCategories_ParentId",
                        column: x => x.ParentId,
                        principalTable: "QuestionBankCategories",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "BankQuestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerTeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentVersionNo = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Difficulty = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    SearchText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Source = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankQuestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankQuestions_QuestionBankCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "QuestionBankCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BankShares",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerTeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TeacherId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Role = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    CategoryPath = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankShares", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankShares_AspNetUsers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankShares_QuestionBankCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "QuestionBankCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TestDrawRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IncludeSubcategories = table.Column<bool>(type: "bit", nullable: false),
                    Difficulty = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: true),
                    TagsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Count = table.Column<int>(type: "int", nullable: false),
                    PointsEach = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    BalanceDifficulty = table.Column<bool>(type: "bit", nullable: false),
                    OrderIndex = table.Column<int>(type: "int", nullable: false),
                    ResolvedPoints = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TestDrawRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TestDrawRules_QuestionBankCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "QuestionBankCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TestDrawRules_Tests_TestId",
                        column: x => x.TestId,
                        principalTable: "Tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BankQuestionTags",
                columns: table => new
                {
                    BankQuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tag = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankQuestionTags", x => new { x.BankQuestionId, x.Tag });
                    table.ForeignKey(
                        name: "FK_BankQuestionTags_BankQuestions_BankQuestionId",
                        column: x => x.BankQuestionId,
                        principalTable: "BankQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BankQuestionVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BankQuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VersionNo = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Points = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    Difficulty = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    OptionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    AnswerKeyJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Explanation = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    ImageFileId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ImageAltText = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Source = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    AiConfidence = table.Column<decimal>(type: "decimal(4,3)", precision: 4, scale: 3, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankQuestionVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BankQuestionVersions_BankQuestions_BankQuestionId",
                        column: x => x.BankQuestionId,
                        principalTable: "BankQuestions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BankQuestionVersions_StoredFiles_ImageFileId",
                        column: x => x.ImageFileId,
                        principalTable: "StoredFiles",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_BankQuestionId",
                table: "Questions",
                column: "BankQuestionId",
                filter: "[BankQuestionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_BankQuestionVersionId",
                table: "Questions",
                column: "BankQuestionVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_DrawRuleId",
                table: "Questions",
                column: "DrawRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_AttemptQuestions_QuestionVersionId",
                table: "AttemptQuestions",
                column: "QuestionVersionId",
                filter: "[QuestionVersionId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BankQuestions_CategoryId_IsArchived",
                table: "BankQuestions",
                columns: new[] { "CategoryId", "IsArchived" });

            migrationBuilder.CreateIndex(
                name: "IX_BankQuestions_OwnerTeacherId_Type_Difficulty",
                table: "BankQuestions",
                columns: new[] { "OwnerTeacherId", "Type", "Difficulty" });

            migrationBuilder.CreateIndex(
                name: "IX_BankQuestionTags_Tag",
                table: "BankQuestionTags",
                column: "Tag");

            migrationBuilder.CreateIndex(
                name: "IX_BankQuestionVersions_BankQuestionId_VersionNo",
                table: "BankQuestionVersions",
                columns: new[] { "BankQuestionId", "VersionNo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankQuestionVersions_ImageFileId",
                table: "BankQuestionVersions",
                column: "ImageFileId");

            migrationBuilder.CreateIndex(
                name: "IX_BankShares_CategoryId_TeacherId",
                table: "BankShares",
                columns: new[] { "CategoryId", "TeacherId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankShares_TeacherId_OwnerTeacherId",
                table: "BankShares",
                columns: new[] { "TeacherId", "OwnerTeacherId" });

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankCategories_OwnerTeacherId_ParentId_Name",
                table: "QuestionBankCategories",
                columns: new[] { "OwnerTeacherId", "ParentId", "Name" },
                unique: true,
                filter: "[ParentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankCategories_ParentId",
                table: "QuestionBankCategories",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionBankCategories_Path",
                table: "QuestionBankCategories",
                column: "Path",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TestDrawRules_CategoryId",
                table: "TestDrawRules",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_TestDrawRules_TestId_OrderIndex",
                table: "TestDrawRules",
                columns: new[] { "TestId", "OrderIndex" });

            migrationBuilder.AddForeignKey(
                name: "FK_Questions_BankQuestionVersions_BankQuestionVersionId",
                table: "Questions",
                column: "BankQuestionVersionId",
                principalTable: "BankQuestionVersions",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Questions_BankQuestions_BankQuestionId",
                table: "Questions",
                column: "BankQuestionId",
                principalTable: "BankQuestions",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Questions_TestDrawRules_DrawRuleId",
                table: "Questions",
                column: "DrawRuleId",
                principalTable: "TestDrawRules",
                principalColumn: "Id");

            // Row-level security for the bank tables and draw rules. See RowLevelSecurityV3.
            foreach (var statement in RowLevelSecurityV3.Up)
            {
                migrationBuilder.Sql(statement);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var statement in RowLevelSecurityV3.Down)
            {
                migrationBuilder.Sql(statement);
            }

            migrationBuilder.DropForeignKey(
                name: "FK_Questions_BankQuestionVersions_BankQuestionVersionId",
                table: "Questions");

            migrationBuilder.DropForeignKey(
                name: "FK_Questions_BankQuestions_BankQuestionId",
                table: "Questions");

            migrationBuilder.DropForeignKey(
                name: "FK_Questions_TestDrawRules_DrawRuleId",
                table: "Questions");

            migrationBuilder.DropTable(
                name: "BankQuestionTags");

            migrationBuilder.DropTable(
                name: "BankQuestionVersions");

            migrationBuilder.DropTable(
                name: "BankShares");

            migrationBuilder.DropTable(
                name: "TestDrawRules");

            migrationBuilder.DropTable(
                name: "BankQuestions");

            migrationBuilder.DropTable(
                name: "QuestionBankCategories");

            migrationBuilder.DropIndex(
                name: "IX_Questions_BankQuestionId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_BankQuestionVersionId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_DrawRuleId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_AttemptQuestions_QuestionVersionId",
                table: "AttemptQuestions");

            migrationBuilder.DropColumn(
                name: "BankQuestionId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "BankQuestionVersionId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "BankVersionNo",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "DrawRuleId",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "QuestionVersionId",
                table: "AttemptQuestions");
        }
    }
}
