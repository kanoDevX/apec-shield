using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CalculatedQuestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TimeLimitSeconds",
                table: "Questions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TimeLimitSeconds",
                table: "BankQuestionVersions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ExpectedValue",
                table: "AttemptQuestions",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "QuestionDeadlineAt",
                table: "AttemptQuestions",
                type: "datetimeoffset(3)",
                precision: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VariablesJson",
                table: "AttemptQuestions",
                type: "varchar(1000)",
                unicode: false,
                maxLength: 1000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TimeLimitSeconds",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "TimeLimitSeconds",
                table: "BankQuestionVersions");

            migrationBuilder.DropColumn(
                name: "ExpectedValue",
                table: "AttemptQuestions");

            migrationBuilder.DropColumn(
                name: "QuestionDeadlineAt",
                table: "AttemptQuestions");

            migrationBuilder.DropColumn(
                name: "VariablesJson",
                table: "AttemptQuestions");
        }
    }
}
