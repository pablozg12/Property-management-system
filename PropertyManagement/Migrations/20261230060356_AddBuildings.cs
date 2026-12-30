using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddBuildings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Properties",
                type: "varchar(200)",
                maxLength: 200,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "IdBuilding",
                table: "Properties",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Zone",
                table: "Properties",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Buildings",
                columns: table => new
                {
                    IdBuilding = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    IdOwner = table.Column<long>(type: "bigint", nullable: false),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Zone = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Address = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PhotoPaths = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Buildings", x => x.IdBuilding);
                    table.ForeignKey(
                        name: "FK_Buildings_Users_IdOwner",
                        column: x => x.IdOwner,
                        principalTable: "Users",
                        principalColumn: "IdUser",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Properties_IdBuilding",
                table: "Properties",
                column: "IdBuilding");

            migrationBuilder.CreateIndex(
                name: "IX_Buildings_IdOwner",
                table: "Buildings",
                column: "IdOwner");

            // Los departamentos que ya existen (tipo 0) pasan a un edificio "Sin edificio", uno por dueño
            migrationBuilder.Sql("INSERT INTO Buildings (IdOwner, Name, PhotoPaths) SELECT DISTINCT IdOwner, 'Sin edificio', '[]' FROM Properties WHERE Type = 0;");
            migrationBuilder.Sql("UPDATE Properties p JOIN Buildings b ON b.IdOwner = p.IdOwner SET p.IdBuilding = b.IdBuilding WHERE p.Type = 0;");

            migrationBuilder.AddForeignKey(
                name: "FK_Properties_Buildings_IdBuilding",
                table: "Properties",
                column: "IdBuilding",
                principalTable: "Buildings",
                principalColumn: "IdBuilding",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Properties_Buildings_IdBuilding",
                table: "Properties");

            migrationBuilder.DropTable(
                name: "Buildings");

            migrationBuilder.DropIndex(
                name: "IX_Properties_IdBuilding",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "IdBuilding",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "Zone",
                table: "Properties");
        }
    }
}
