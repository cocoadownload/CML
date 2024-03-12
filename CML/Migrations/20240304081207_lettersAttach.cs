using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class lettersAttach : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LettersLetter_Id",
                schema: "public",
                table: "Attach",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attach_Letter_LettersLetter_Id",
                schema: "public",
                table: "Attach");

            migrationBuilder.DropIndex(
                name: "IX_Attach_LettersLetter_Id",
                schema: "public",
                table: "Attach");
            migrationBuilder.DropColumn(
                name: "LettersLetter_Id",
                schema: "public",
                table: "Attach");
        }
    }
}
