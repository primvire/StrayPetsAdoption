using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCatProfilesPhotosAndAddresses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_Status",
                table: "Pets");

            migrationBuilder.RenameColumn(
                name: "Description",
                table: "Pets",
                newName: "Story");

            migrationBuilder.AddColumn<string>(
                name: "FivFelvStatus",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "NotTested");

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

            migrationBuilder.AddColumn<bool>(
                name: "IsFosterNeeded",
                table: "Pets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsSpayedNeutered",
                table: "Pets",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MedicalNotes",
                table: "Pets",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PersonalityTraits",
                table: "Pets",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "VaccinationStatus",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "Barangay",
                table: "AdoptionApplications",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CityOrMunicipality",
                table: "AdoptionApplications",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                table: "AdoptionApplications",
                type: "nchar(4)",
                fixedLength: true,
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Province",
                table: "AdoptionApplications",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Region",
                table: "AdoptionApplications",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StreetAddress",
                table: "AdoptionApplications",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PetPhotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PetId = table.Column<int>(type: "int", nullable: false),
                    PhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    Caption = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PetPhotos_Pets_PetId",
                        column: x => x.PetId,
                        principalTable: "Pets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_FivFelvStatus",
                table: "Pets",
                sql: "[FivFelvStatus] IN (N'NotTested', N'Negative', N'Positive')");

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

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_Status",
                table: "Pets",
                sql: "[Status] IN (N'Available', N'Pending', N'Adopted', N'NeedsFoster', N'Reunited')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_VaccinationStatus",
                table: "Pets",
                sql: "[VaccinationStatus] IN (N'Unknown', N'NotVaccinated', N'Partial', N'UpToDate')");

            migrationBuilder.CreateIndex(
                name: "IX_PetPhotos_PetId_DisplayOrder",
                table: "PetPhotos",
                columns: new[] { "PetId", "DisplayOrder" });

            // Every existing listing's photo becomes its first, primary gallery photo.
            migrationBuilder.Sql(
                """
                INSERT INTO PetPhotos (PetId, PhotoUrl, IsPrimary, DisplayOrder, Caption, CreatedAt)
                SELECT Id, PhotoUrl, 1, 0, NULL, SYSDATETIMEOFFSET()
                FROM Pets
                WHERE PhotoUrl IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old status rule knows neither new status.
            migrationBuilder.Sql("UPDATE Pets SET Status = 'Available' WHERE Status IN ('NeedsFoster', 'Reunited');");

            migrationBuilder.DropTable(
                name: "PetPhotos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_FivFelvStatus",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_GoodWithCats",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_GoodWithDogs",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_GoodWithKids",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_Status",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_VaccinationStatus",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "FivFelvStatus",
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

            migrationBuilder.DropColumn(
                name: "IsFosterNeeded",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "IsSpayedNeutered",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "MedicalNotes",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "PersonalityTraits",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "VaccinationStatus",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "Barangay",
                table: "AdoptionApplications");

            migrationBuilder.DropColumn(
                name: "CityOrMunicipality",
                table: "AdoptionApplications");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                table: "AdoptionApplications");

            migrationBuilder.DropColumn(
                name: "Province",
                table: "AdoptionApplications");

            migrationBuilder.DropColumn(
                name: "Region",
                table: "AdoptionApplications");

            migrationBuilder.DropColumn(
                name: "StreetAddress",
                table: "AdoptionApplications");

            migrationBuilder.RenameColumn(
                name: "Story",
                table: "Pets",
                newName: "Description");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_Status",
                table: "Pets",
                sql: "[Status] IN (N'Available', N'Pending', N'Adopted')");
        }
    }
}
