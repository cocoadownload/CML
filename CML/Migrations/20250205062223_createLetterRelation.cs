using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class createLetterRelation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Letter_Num",
                schema: "public",
                table: "Letter",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.CreateIndex(
                name: "IX_CreaterLetter_Letter_Id",
                schema: "public",
                table: "CreaterLetter",
                column: "Letter_Id");

            migrationBuilder.CreateIndex(
                name: "IX_CreaterLetter_User_Id",
                schema: "public",
                table: "CreaterLetter",
                column: "User_Id");

            migrationBuilder.AddForeignKey(
                name: "FK_CreaterLetter_AspNetUsers_User_Id",
                schema: "public",
                table: "CreaterLetter",
                column: "User_Id",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_CreaterLetter_Letter_Letter_Id",
                schema: "public",
                table: "CreaterLetter",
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
                name: "FK_CreaterLetter_AspNetUsers_User_Id",
                schema: "public",
                table: "CreaterLetter");

            migrationBuilder.DropForeignKey(
                name: "FK_CreaterLetter_Letter_Letter_Id",
                schema: "public",
                table: "CreaterLetter");

            migrationBuilder.DropIndex(
                name: "IX_CreaterLetter_Letter_Id",
                schema: "public",
                table: "CreaterLetter");

            migrationBuilder.DropIndex(
                name: "IX_CreaterLetter_User_Id",
                schema: "public",
                table: "CreaterLetter");

            migrationBuilder.AlterColumn<string>(
                name: "Letter_Num",
                schema: "public",
                table: "Letter",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
