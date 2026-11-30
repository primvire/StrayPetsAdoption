using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVerificationCodeAttemptLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AttemptCount",
                table: "EmailVerificationCodes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "UX_EmailVerificationCodes_User_Purpose_Unused",
                table: "EmailVerificationCodes",
                columns: new[] { "UserId", "Purpose" },
                unique: true,
                filter: "[IsUsed] = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_EmailVerificationCodes_User_Purpose_Unused",
                table: "EmailVerificationCodes");

            migrationBuilder.DropColumn(
                name: "AttemptCount",
                table: "EmailVerificationCodes");
        }
    }
}
