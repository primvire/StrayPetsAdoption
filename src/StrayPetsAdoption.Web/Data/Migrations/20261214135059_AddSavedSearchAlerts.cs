using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSavedSearchAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SavedSearchAlerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Search = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Species = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    MinAgeMonths = table.Column<int>(type: "int", nullable: true),
                    MaxAgeMonths = table.Column<int>(type: "int", nullable: true),
                    Size = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Sex = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Region = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Province = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CityOrMunicipality = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FosterOnly = table.Column<bool>(type: "bit", nullable: false),
                    SpayedNeutered = table.Column<bool>(type: "bit", nullable: false),
                    Traits = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastNotifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SavedSearchAlerts", x => x.Id);
                    table.CheckConstraint("CK_SavedSearchAlerts_Sex", "[Sex] IN (N'Male', N'Female', N'Unknown')");
                    table.CheckConstraint("CK_SavedSearchAlerts_Size", "[Size] IN (N'Small', N'Medium', N'Large')");
                    table.CheckConstraint("CK_SavedSearchAlerts_Species", "[Species] IN (N'Dog', N'Cat', N'Other')");
                    table.ForeignKey(
                        name: "FK_SavedSearchAlerts_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearchAlerts_IsActive_Species",
                table: "SavedSearchAlerts",
                columns: new[] { "IsActive", "Species" });

            migrationBuilder.CreateIndex(
                name: "IX_SavedSearchAlerts_UserId_CreatedAt",
                table: "SavedSearchAlerts",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SavedSearchAlerts");
        }
    }
}
