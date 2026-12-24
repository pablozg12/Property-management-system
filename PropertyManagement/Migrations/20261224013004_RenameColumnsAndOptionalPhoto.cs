using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyManagement.Migrations
{
    /// <inheritdoc />
    public partial class RenameColumnsAndOptionalPhoto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "state",
                table: "Users",
                newName: "State");

            migrationBuilder.RenameColumn(
                name: "phoneNum",
                table: "Users",
                newName: "PhoneNum");

            migrationBuilder.RenameColumn(
                name: "password",
                table: "Users",
                newName: "Password");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "Users",
                newName: "Name");

            migrationBuilder.RenameColumn(
                name: "lastNamePaternal",
                table: "Users",
                newName: "LastNamePaternal");

            migrationBuilder.RenameColumn(
                name: "lastNameMaternal",
                table: "Users",
                newName: "LastNameMaternal");

            migrationBuilder.RenameColumn(
                name: "email",
                table: "Users",
                newName: "Email");

            migrationBuilder.RenameColumn(
                name: "debt",
                table: "Users",
                newName: "Debt");

            migrationBuilder.RenameColumn(
                name: "photoRute",
                table: "Users",
                newName: "PhotoPath");

            migrationBuilder.RenameColumn(
                name: "state",
                table: "Rents",
                newName: "State");

            migrationBuilder.RenameColumn(
                name: "startDate",
                table: "Rents",
                newName: "StartDate");

            migrationBuilder.RenameColumn(
                name: "finishDate",
                table: "Rents",
                newName: "FinishDate");

            migrationBuilder.RenameColumn(
                name: "amount",
                table: "Rents",
                newName: "Amount");

            migrationBuilder.RenameColumn(
                name: "state",
                table: "Properties",
                newName: "State");

            migrationBuilder.RenameColumn(
                name: "name",
                table: "Properties",
                newName: "Name");

            migrationBuilder.RenameColumn(
                name: "monthlyPayment",
                table: "Properties",
                newName: "MonthlyPayment");

            migrationBuilder.RenameColumn(
                name: "description",
                table: "Properties",
                newName: "Description");

            migrationBuilder.RenameColumn(
                name: "photoRutes",
                table: "Properties",
                newName: "PhotoPaths");

            migrationBuilder.RenameColumn(
                name: "residue",
                table: "Payments",
                newName: "Residue");

            migrationBuilder.RenameColumn(
                name: "paymethod",
                table: "Payments",
                newName: "PayMethod");

            migrationBuilder.RenameColumn(
                name: "payDate",
                table: "Payments",
                newName: "PayDate");

            migrationBuilder.RenameColumn(
                name: "details",
                table: "Payments",
                newName: "Details");

            migrationBuilder.RenameColumn(
                name: "amount",
                table: "Payments",
                newName: "Amount");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "State",
                table: "Users",
                newName: "state");

            migrationBuilder.RenameColumn(
                name: "PhoneNum",
                table: "Users",
                newName: "phoneNum");

            migrationBuilder.RenameColumn(
                name: "Password",
                table: "Users",
                newName: "password");

            migrationBuilder.RenameColumn(
                name: "Name",
                table: "Users",
                newName: "name");

            migrationBuilder.RenameColumn(
                name: "LastNamePaternal",
                table: "Users",
                newName: "lastNamePaternal");

            migrationBuilder.RenameColumn(
                name: "LastNameMaternal",
                table: "Users",
                newName: "lastNameMaternal");

            migrationBuilder.RenameColumn(
                name: "Email",
                table: "Users",
                newName: "email");

            migrationBuilder.RenameColumn(
                name: "Debt",
                table: "Users",
                newName: "debt");

            migrationBuilder.RenameColumn(
                name: "PhotoPath",
                table: "Users",
                newName: "photoRute");

            migrationBuilder.RenameColumn(
                name: "State",
                table: "Rents",
                newName: "state");

            migrationBuilder.RenameColumn(
                name: "StartDate",
                table: "Rents",
                newName: "startDate");

            migrationBuilder.RenameColumn(
                name: "FinishDate",
                table: "Rents",
                newName: "finishDate");

            migrationBuilder.RenameColumn(
                name: "Amount",
                table: "Rents",
                newName: "amount");

            migrationBuilder.RenameColumn(
                name: "State",
                table: "Properties",
                newName: "state");

            migrationBuilder.RenameColumn(
                name: "Name",
                table: "Properties",
                newName: "name");

            migrationBuilder.RenameColumn(
                name: "MonthlyPayment",
                table: "Properties",
                newName: "monthlyPayment");

            migrationBuilder.RenameColumn(
                name: "Description",
                table: "Properties",
                newName: "description");

            migrationBuilder.RenameColumn(
                name: "PhotoPaths",
                table: "Properties",
                newName: "photoRutes");

            migrationBuilder.RenameColumn(
                name: "Residue",
                table: "Payments",
                newName: "residue");

            migrationBuilder.RenameColumn(
                name: "PayMethod",
                table: "Payments",
                newName: "paymethod");

            migrationBuilder.RenameColumn(
                name: "PayDate",
                table: "Payments",
                newName: "payDate");

            migrationBuilder.RenameColumn(
                name: "Details",
                table: "Payments",
                newName: "details");

            migrationBuilder.RenameColumn(
                name: "Amount",
                table: "Payments",
                newName: "amount");
        }
    }
}
