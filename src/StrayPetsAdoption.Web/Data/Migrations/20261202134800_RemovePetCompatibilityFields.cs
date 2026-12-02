using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemovePetCompatibilityFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_GoodWithCats",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_GoodWithDogs",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_GoodWithKids",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "GoodWithCats",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "GoodWithDogs",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "GoodWithKids",
                table: "Pets");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GoodWithCats",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "GoodWithDogs",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "GoodWithKids",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_GoodWithCats",
                table: "Pets",
                sql: "[GoodWithCats] IN (N'Unknown', N'Yes', N'No')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_GoodWithDogs",
                table: "Pets",
                sql: "[GoodWithDogs] IN (N'Unknown', N'Yes', N'No')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_GoodWithKids",
                table: "Pets",
                sql: "[GoodWithKids] IN (N'Unknown', N'Yes', N'No')");
        }
    }
}
