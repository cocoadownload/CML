using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class addUserLettersRelation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.CreateTable(
                name: "ApplicationUserLetter",
                columns: table => new
                {
                    LettersLetter_Id = table.Column<int>(type: "integer", nullable: false),
                    UsersId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationUserLetter", x => new { x.LettersLetter_Id, x.UsersId });
                    table.ForeignKey(
                        name: "FK_ApplicationUserLetter_AspNetUsers_UsersId",
                        column: x => x.UsersId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ApplicationUserLetter_Letter_LettersLetter_Id",
                        column: x => x.LettersLetter_Id,
                        principalSchema: "public",
                        principalTable: "Letter",
                        principalColumn: "Letter_Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationUserLetter_UsersId",
                table: "ApplicationUserLetter",
                column: "UsersId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApplicationUserLetter");

        }
    }
}
