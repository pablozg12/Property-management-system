using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddSuperAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Users",
                type: "tinyint(1)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSuperAdmin",
                table: "Users",
                type: "tinyint(1)",
                nullable: true);

            // Los administradores que ya existen conservan el acceso, y el más antiguo pasa a ser superadmin
            migrationBuilder.Sql("UPDATE Users SET IsActive = 1, IsSuperAdmin = 0 WHERE Discriminator = 'UserAdmin';");
            migrationBuilder.Sql("UPDATE Users SET IsSuperAdmin = 1 WHERE Discriminator = 'UserAdmin' ORDER BY IdUser LIMIT 1;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IsSuperAdmin",
                table: "Users");
        }
    }
}
