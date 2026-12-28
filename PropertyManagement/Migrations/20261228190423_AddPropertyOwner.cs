using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddPropertyOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "IdOwner",
                table: "Properties",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "ClientLinks",
                columns: table => new
                {
                    IdClient = table.Column<long>(type: "bigint", nullable: false),
                    IdAdmin = table.Column<long>(type: "bigint", nullable: false),
                    IsBlocked = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientLinks", x => new { x.IdClient, x.IdAdmin });
                    table.ForeignKey(
                        name: "FK_ClientLinks_Users_IdAdmin",
                        column: x => x.IdAdmin,
                        principalTable: "Users",
                        principalColumn: "IdUser",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClientLinks_Users_IdClient",
                        column: x => x.IdClient,
                        principalTable: "Users",
                        principalColumn: "IdUser",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Properties_IdOwner",
                table: "Properties",
                column: "IdOwner");

            migrationBuilder.CreateIndex(
                name: "IX_ClientLinks_IdAdmin",
                table: "ClientLinks",
                column: "IdAdmin");

            // Las propiedades y los clientes que ya existen pasan al superadmin, que después puede repartirlos
            migrationBuilder.Sql("UPDATE Properties SET IdOwner = (SELECT IdUser FROM Users WHERE Discriminator = 'UserAdmin' ORDER BY IsSuperAdmin DESC, IdUser LIMIT 1);");
            migrationBuilder.Sql("INSERT INTO ClientLinks (IdClient, IdAdmin, IsBlocked) SELECT c.IdUser, a.IdUser, 0 FROM Users c JOIN (SELECT IdUser FROM Users WHERE Discriminator = 'UserAdmin' ORDER BY IsSuperAdmin DESC, IdUser LIMIT 1) a WHERE c.Discriminator = 'UserClient';");

            migrationBuilder.AddForeignKey(
                name: "FK_Properties_Users_IdOwner",
                table: "Properties",
                column: "IdOwner",
                principalTable: "Users",
                principalColumn: "IdUser",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Properties_Users_IdOwner",
                table: "Properties");

            migrationBuilder.DropTable(
                name: "ClientLinks");

            migrationBuilder.DropIndex(
                name: "IX_Properties_IdOwner",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "IdOwner",
                table: "Properties");
        }
    }
}
