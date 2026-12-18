using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateAccountReportModerationActions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected', N'ListingApproved', N'ListingRejected', N'AccountReportReviewed', N'AccountReportDismissed', N'UserWarned')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ModerationLogs_Action",
                table: "ModerationLogs",
                sql: "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected', N'ListingApproved', N'ListingRejected', N'AccountReportReviewed', N'AccountReportDismissed')");
        }
    }
}
