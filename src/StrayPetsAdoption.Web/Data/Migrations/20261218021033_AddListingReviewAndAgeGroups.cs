using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddListingReviewAndAgeGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            // SQL Server will not alter a column that a CHECK constraint uses, so CK_Pets_AgeMonths is dropped around it.
            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_AgeMonths",
                table: "Pets");

            migrationBuilder.AlterColumn<int>(
                name: "AgeMonths",
                table: "Pets",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_AgeMonths",
                table: "Pets",
                sql: "[AgeMonths] >= 0");

            migrationBuilder.AddColumn<string>(
                name: "AgeGroup",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Unknown");

            migrationBuilder.AddColumn<string>(
                name: "AgeInformation",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Known");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ListingReviewedAt",
                table: "Pets",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListingReviewedById",
                table: "Pets",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListingStatus",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "Pets",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SubmittedForReviewAt",
                table: "Pets",
                type: "datetimeoffset",
                nullable: true);

            // Existing listings stay public (ListingStatus defaults to Approved, AgeInformation to Known) and get the
            // life stage that fits their age, as PetAge.GroupForMonths decides.
            migrationBuilder.Sql("""
                UPDATE [Pets] SET [AgeGroup] = CASE
                    WHEN [AgeMonths] < 12 THEN CASE [Species] WHEN N'Dog' THEN N'Puppy' WHEN N'Cat' THEN N'Kitten' ELSE N'Baby' END
                    WHEN [AgeMonths] < 36 THEN N'Young'
                    WHEN [AgeMonths] < 96 THEN N'Adult'
                    ELSE N'Senior'
                END
                WHERE [AgeMonths] IS NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Pets_ListingStatus_SubmittedForReviewAt",
                table: "Pets",
                columns: new[] { "ListingStatus", "SubmittedForReviewAt" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_AgeGroup",
                table: "Pets",
                sql: "[AgeGroup] IN (N'Unknown', N'Puppy', N'Kitten', N'Baby', N'Young', N'Adult', N'Senior')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_AgeInformation",
                table: "Pets",
                sql: "[AgeInformation] IN (N'Known', N'Estimated', N'Unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_ListingStatus",
                table: "Pets",
                sql: "[ListingStatus] IN (N'Draft', N'PendingReview', N'Approved', N'Rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_UnknownAgeHasNoMonths",
                table: "Pets",
                sql: "[AgeInformation] <> N'Unknown' OR [AgeMonths] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected', N'ListingApproved', N'ListingRejected')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Pets_ListingStatus_SubmittedForReviewAt",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_AgeGroup",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_AgeInformation",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_ListingStatus",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_UnknownAgeHasNoMonths",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            migrationBuilder.DropColumn(
                name: "AgeGroup",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "AgeInformation",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "ListingReviewedAt",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "ListingReviewedById",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "ListingStatus",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "SubmittedForReviewAt",
                table: "Pets");

            // Before this migration every listing had a number of months.
            migrationBuilder.Sql("UPDATE [Pets] SET [AgeMonths] = 0 WHERE [AgeMonths] IS NULL;");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_AgeMonths",
                table: "Pets");

            migrationBuilder.AlterColumn<int>(
                name: "AgeMonths",
                table: "Pets",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_AgeMonths",
                table: "Pets",
                sql: "[AgeMonths] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected')");
        }
    }
}
