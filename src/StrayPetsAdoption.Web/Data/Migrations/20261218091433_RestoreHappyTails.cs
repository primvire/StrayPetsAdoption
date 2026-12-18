using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class RestoreHappyTails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            migrationBuilder.CreateTable(
                name: "HappyTailStories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdoptionApplicationId = table.Column<int>(type: "int", nullable: false),
                    PetId = table.Column<int>(type: "int", nullable: false),
                    SubmittedByUserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    StoryBody = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AfterPhotoUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    AdoptedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsApprovedForPublic = table.Column<bool>(type: "bit", nullable: false),
                    IsFeatured = table.Column<bool>(type: "bit", nullable: false),
                    ModerationNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReviewedByAdminId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HappyTailStories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HappyTailStories_AdoptionApplications_AdoptionApplicationId",
                        column: x => x.AdoptionApplicationId,
                        principalTable: "AdoptionApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HappyTailStories_AspNetUsers_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HappyTailStories_Pets_PetId",
                        column: x => x.PetId,
                        principalTable: "Pets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected', N'ListingApproved', N'ListingRejected', N'AccountReportReviewed', N'AccountReportDismissed', N'UserWarned', N'HappyTailApproved', N'HappyTailHidden', N'HappyTailFeatured', N'HappyTailUnfeatured')");

            migrationBuilder.CreateIndex(
                name: "IX_HappyTailStories_AdoptionApplicationId",
                table: "HappyTailStories",
                column: "AdoptionApplicationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HappyTailStories_IsApprovedForPublic_ReviewedAt",
                table: "HappyTailStories",
                columns: new[] { "IsApprovedForPublic", "ReviewedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HappyTailStories_IsFeatured",
                table: "HappyTailStories",
                column: "IsFeatured",
                unique: true,
                filter: "[IsFeatured] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_HappyTailStories_PetId",
                table: "HappyTailStories",
                column: "PetId");

            migrationBuilder.CreateIndex(
                name: "IX_HappyTailStories_SubmittedByUserId",
                table: "HappyTailStories",
                column: "SubmittedByUserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HappyTailStories");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected', N'ListingApproved', N'ListingRejected', N'AccountReportReviewed', N'AccountReportDismissed', N'UserWarned')");
        }
    }
}
