using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class LetterRes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            

            migrationBuilder.CreateTable(
                name: "Responsives",
                schema: "public",
                columns: table => new
                {
                    Res_Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    User_Id = table.Column<string>(type: "text", nullable: false),
                    Res_Text = table.Column<string>(type: "text", nullable: false),
                    Letter_Id = table.Column<int>(type: "integer", nullable: false),
                    Res_Date = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Responsives", x => x.Res_Id);
                    table.ForeignKey(
                        name: "FK_Responsives_Letter_Letter_Id",
                        column: x => x.Letter_Id,
                        principalSchema: "public",
                        principalTable: "Letter",
                        principalColumn: "Letter_Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Responsives_Letter_Id",
                schema: "public",
                table: "Responsives",
                column: "Letter_Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            
            migrationBuilder.DropTable(
                name: "Responsives",
                schema: "public");
        }
    }
}
