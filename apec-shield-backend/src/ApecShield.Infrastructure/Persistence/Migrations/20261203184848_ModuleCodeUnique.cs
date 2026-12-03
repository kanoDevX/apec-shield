using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ApecShield.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ModuleCodeUnique : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "UX_Modules_OwnerTeacherId_Code",
                table: "Modules",
                columns: new[] { "OwnerTeacherId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Modules_OwnerTeacherId_Code",
                table: "Modules");
        }
    }
}
