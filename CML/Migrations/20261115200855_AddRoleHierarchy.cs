using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CML.Migrations
{
    /// <inheritdoc />
    public partial class AddRoleHierarchy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RoleHierarchy",
                schema: "public",
                columns: table => new
                {
                    RoleId = table.Column<string>(type: "text", nullable: false),
                    ParentRoleId = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleHierarchy", x => x.RoleId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoleHierarchy",
                schema: "public");
        }
    }
}
