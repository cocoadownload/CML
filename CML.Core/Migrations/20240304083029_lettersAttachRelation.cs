using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class lettersAttachRelation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attach_Letter_LettersLetter_Id",
                schema: "public",
                table: "Attach");

            migrationBuilder.DropIndex(
                name: "IX_Attach_LettersLetter_Id",
                schema: "public",
                table: "Attach");

            migrationBuilder.CreateIndex(
                name: "IX_Attach_Letter_Id",
                schema: "public",
                table: "Attach",
                column: "Letter_Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Attach_Letter_Letter_Id",
                schema: "public",
                table: "Attach",
                column: "Letter_Id",
                principalSchema: "public",
                principalTable: "Letter",
                principalColumn: "Letter_Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attach_Letter_Letter_Id",
                schema: "public",
                table: "Attach");

            migrationBuilder.DropIndex(
                name: "IX_Attach_Letter_Id",
                schema: "public",
                table: "Attach");

            migrationBuilder.CreateIndex(
                name: "IX_Attach_LettersLetter_Id",
                schema: "public",
                table: "Attach",
                column: "LettersLetter_Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Attach_Letter_LettersLetter_Id",
                schema: "public",
                table: "Attach",
                column: "LettersLetter_Id",
                principalSchema: "public",
                principalTable: "Letter",
                principalColumn: "Letter_Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
