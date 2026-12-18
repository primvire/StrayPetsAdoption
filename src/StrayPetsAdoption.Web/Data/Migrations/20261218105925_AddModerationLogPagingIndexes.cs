using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddModerationLogPagingIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_ModerationLogs_Action_CreatedAt_Id",
                table: "ModerationLogs",
                columns: new[] { "Action", "CreatedAt", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_ModerationLogs_CreatedAt_Id",
                table: "ModerationLogs",
                columns: new[] { "CreatedAt", "Id" },
                descending: new bool[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ModerationLogs_Action_CreatedAt_Id",
                table: "ModerationLogs");

            migrationBuilder.DropIndex(
                name: "IX_ModerationLogs_CreatedAt_Id",
                table: "ModerationLogs");
        }
    }
}
