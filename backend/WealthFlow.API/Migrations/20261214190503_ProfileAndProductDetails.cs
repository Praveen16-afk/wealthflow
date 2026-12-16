using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WealthFlow.API.Migrations
{
    /// <inheritdoc />
    public partial class ProfileAndProductDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AadhaarNumber",
                table: "CustomerProfiles",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Occupation",
                table: "CustomerProfiles",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PANNumber",
                table: "CustomerProfiles",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProductDetails",
                table: "Applications",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AadhaarNumber",
                table: "CustomerProfiles");

            migrationBuilder.DropColumn(
                name: "Occupation",
                table: "CustomerProfiles");

            migrationBuilder.DropColumn(
                name: "PANNumber",
                table: "CustomerProfiles");

            migrationBuilder.DropColumn(
                name: "ProductDetails",
                table: "Applications");
        }
    }
}
