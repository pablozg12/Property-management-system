using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddRentDeposit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Deposit",
                table: "Rents",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DepositRefund",
                table: "Rents",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "DepositSettledAt",
                table: "Rents",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DepositDeductions",
                columns: table => new
                {
                    IdDeduction = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    IdRent = table.Column<long>(type: "bigint", nullable: false),
                    Concept = table.Column<int>(type: "int", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    Details = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepositDeductions", x => x.IdDeduction);
                    table.ForeignKey(
                        name: "FK_DepositDeductions_Rents_IdRent",
                        column: x => x.IdRent,
                        principalTable: "Rents",
                        principalColumn: "IdRent",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DepositDeductions_IdRent",
                table: "DepositDeductions",
                column: "IdRent");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DepositDeductions");

            migrationBuilder.DropColumn(
                name: "Deposit",
                table: "Rents");

            migrationBuilder.DropColumn(
                name: "DepositRefund",
                table: "Rents");

            migrationBuilder.DropColumn(
                name: "DepositSettledAt",
                table: "Rents");
        }
    }
}
