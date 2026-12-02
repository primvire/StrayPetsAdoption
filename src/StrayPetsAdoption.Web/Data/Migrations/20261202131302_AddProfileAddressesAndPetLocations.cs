using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProfileAddressesAndPetLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The free-text city becomes the address's city or municipality, kept as typed.
            migrationBuilder.RenameColumn(
                name: "City",
                table: "UserProfiles",
                newName: "CityOrMunicipality");

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "UserProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Barangay",
                table: "UserProfiles",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactNumber",
                table: "UserProfiles",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                table: "UserProfiles",
                type: "nchar(4)",
                fixedLength: true,
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "UserProfiles",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StreetAddress",
                table: "UserProfiles",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CityOrMunicipality",
                table: "Pets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "Pets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "Pets",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Barangay",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "Region",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "ContactNumber",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "Province",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "StreetAddress",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "CityOrMunicipality",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "Province",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "Region",
                table: "Pets");

            migrationBuilder.RenameColumn(
                name: "CityOrMunicipality",
                table: "UserProfiles",
                newName: "City");
        }
    }
}
