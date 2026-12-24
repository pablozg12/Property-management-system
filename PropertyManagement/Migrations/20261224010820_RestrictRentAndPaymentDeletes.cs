using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyManagement.Migrations
{
    /// <inheritdoc />
    public partial class RestrictRentAndPaymentDeletes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_Rents_IdRent",
                table: "Payments");

            migrationBuilder.DropForeignKey(
                name: "FK_Rents_Properties_IdProperty",
                table: "Rents");

            migrationBuilder.DropForeignKey(
                name: "FK_Rents_Users_IdClient",
                table: "Rents");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Rents_IdRent",
                table: "Payments",
                column: "IdRent",
                principalTable: "Rents",
                principalColumn: "IdRent",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Rents_Properties_IdProperty",
                table: "Rents",
                column: "IdProperty",
                principalTable: "Properties",
                principalColumn: "IdProperty",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Rents_Users_IdClient",
                table: "Rents",
                column: "IdClient",
                principalTable: "Users",
                principalColumn: "IdUser",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_Rents_IdRent",
                table: "Payments");

            migrationBuilder.DropForeignKey(
                name: "FK_Rents_Properties_IdProperty",
                table: "Rents");

            migrationBuilder.DropForeignKey(
                name: "FK_Rents_Users_IdClient",
                table: "Rents");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_Rents_IdRent",
                table: "Payments",
                column: "IdRent",
                principalTable: "Rents",
                principalColumn: "IdRent",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Rents_Properties_IdProperty",
                table: "Rents",
                column: "IdProperty",
                principalTable: "Properties",
                principalColumn: "IdProperty",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Rents_Users_IdClient",
                table: "Rents",
                column: "IdClient",
                principalTable: "Users",
                principalColumn: "IdUser",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
