using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class AddSoftDeleteToLetterAndAttach : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                schema: "public",
                table: "Letter",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                schema: "public",
                table: "Attach",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsDeleted",
                schema: "public",
                table: "Letter");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                schema: "public",
                table: "Attach");
        }
    }
}
