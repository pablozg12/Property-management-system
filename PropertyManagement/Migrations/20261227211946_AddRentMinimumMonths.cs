using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddRentMinimumMonths : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MinimumMonths",
                table: "Rents",
                type: "int",
                nullable: false,
                defaultValue: 6);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MinimumMonths",
                table: "Rents");
        }
    }
}
