using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class changeLetterRelation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CreaterLetter_Letter_Id",
                schema: "public",
                table: "CreaterLetter");

            migrationBuilder.CreateIndex(
                name: "IX_CreaterLetter_Letter_Id",
                schema: "public",
                table: "CreaterLetter",
                column: "Letter_Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CreaterLetter_Letter_Id",
                schema: "public",
                table: "CreaterLetter");

            migrationBuilder.CreateIndex(
                name: "IX_CreaterLetter_Letter_Id",
                schema: "public",
                table: "CreaterLetter",
                column: "Letter_Id");
        }
    }
}
