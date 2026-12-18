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

            // 20261217191559_AddListingApprovalWorkflow (on main, already deployed) added an approval workflow with
            // ApprovalStatus, ListingRejectionReason, ListingReviewedAt and ListingReviewedByAdminId. This migration
            // replaces it with ListingStatus (adding Draft) and keeps its data: ListingReviewedAt is reused as is, the
            // reason and reviewer columns are renamed, and ApprovalStatus is mapped onto ListingStatus, then dropped.
            migrationBuilder.DropForeignKey(
                name: "FK_Pets_AspNetUsers_ListingReviewedByAdminId",
                table: "Pets");

            migrationBuilder.DropIndex(
                name: "IX_Pets_ListingReviewedByAdminId",
                table: "Pets");

            migrationBuilder.RenameColumn(
                name: "ListingReviewedByAdminId",
                table: "Pets",
                newName: "ListingReviewedById");

            migrationBuilder.RenameColumn(
                name: "ListingRejectionReason",
                table: "Pets",
                newName: "RejectionReason");

            migrationBuilder.AddColumn<string>(
                name: "ListingStatus",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SubmittedForReviewAt",
                table: "Pets",
                type: "datetimeoffset",
                nullable: true);

            // Pending listings wait in the review queue in the order they were made; rejected ones keep their reason.
            migrationBuilder.Sql("""
                UPDATE [Pets] SET
                    [ListingStatus] = CASE [ApprovalStatus]
                        WHEN N'Pending' THEN N'PendingReview'
                        WHEN N'Rejected' THEN N'Rejected'
                        ELSE N'Approved'
                    END,
                    [SubmittedForReviewAt] = CASE WHEN [ApprovalStatus] = N'Approved' THEN NULL ELSE [CreatedAt] END;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_ApprovalStatus",
                table: "Pets");

            migrationBuilder.DropIndex(
                name: "IX_Pets_ApprovalStatus",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Pets");

            // Listings approved before stay public (AgeInformation defaults to Known) and every listing gets the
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

            // Back to 20261217191559_AddListingApprovalWorkflow's columns; a draft becomes pending approval there.
            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatus",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.Sql("""
                UPDATE [Pets] SET [ApprovalStatus] = CASE [ListingStatus]
                    WHEN N'Approved' THEN N'Approved'
                    WHEN N'Rejected' THEN N'Rejected'
                    ELSE N'Pending'
                END;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Pets_ApprovalStatus",
                table: "Pets",
                column: "ApprovalStatus");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_ApprovalStatus",
                table: "Pets",
                sql: "[ApprovalStatus] IN (N'Pending', N'Approved', N'Rejected')");

            migrationBuilder.DropColumn(
                name: "ListingStatus",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "SubmittedForReviewAt",
                table: "Pets");

            migrationBuilder.RenameColumn(
                name: "RejectionReason",
                table: "Pets",
                newName: "ListingRejectionReason");

            migrationBuilder.RenameColumn(
                name: "ListingReviewedById",
                table: "Pets",
                newName: "ListingReviewedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_Pets_ListingReviewedByAdminId",
                table: "Pets",
                column: "ListingReviewedByAdminId");

            migrationBuilder.AddForeignKey(
                name: "FK_Pets_AspNetUsers_ListingReviewedByAdminId",
                table: "Pets",
                column: "ListingReviewedByAdminId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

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
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected', N'ListingApproved', N'ListingRejected')");
        }
    }
}
