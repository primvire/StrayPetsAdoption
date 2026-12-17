using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddListingApprovalWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            migrationBuilder.AddColumn<string>(
                name: "ApprovalStatus",
                table: "Pets",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<string>(
                name: "ListingRejectionReason",
                table: "Pets",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ListingReviewedAt",
                table: "Pets",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ListingReviewedByAdminId",
                table: "Pets",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pets_ApprovalStatus",
                table: "Pets",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_Pets_ListingReviewedByAdminId",
                table: "Pets",
                column: "ListingReviewedByAdminId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pets_ApprovalStatus",
                table: "Pets",
                sql: "[ApprovalStatus] IN (N'Pending', N'Approved', N'Rejected')");

            // Existing listings created before this workflow remain approved and publicly visible.
            migrationBuilder.Sql("UPDATE [Pets] SET [ApprovalStatus] = N'Approved';");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected', N'ListingApproved', N'ListingRejected')");

            migrationBuilder.AddForeignKey(
                name: "FK_Pets_AspNetUsers_ListingReviewedByAdminId",
                table: "Pets",
                column: "ListingReviewedByAdminId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Pets_AspNetUsers_ListingReviewedByAdminId",
                table: "Pets");

            migrationBuilder.DropIndex(
                name: "IX_Pets_ApprovalStatus",
                table: "Pets");

            migrationBuilder.DropIndex(
                name: "IX_Pets_ListingReviewedByAdminId",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pets_ApprovalStatus",
                table: "Pets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "ListingRejectionReason",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "ListingReviewedAt",
                table: "Pets");

            migrationBuilder.DropColumn(
                name: "ListingReviewedByAdminId",
                table: "Pets");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected')");
        }
    }
}
