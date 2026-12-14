using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPendingEmailChange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_EmailVerificationCodes_Purpose",
                table: "EmailVerificationCodes");

            migrationBuilder.AddColumn<string>(
                name: "PendingEmail",
                table: "AspNetUsers",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PendingEmailExpiresAt",
                table: "AspNetUsers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_EmailVerificationCodes_Purpose",
                table: "EmailVerificationCodes",
                sql: "[Purpose] IN (N'EmailVerification', N'PasswordReset', N'EmailChange')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_EmailVerificationCodes_Purpose",
                table: "EmailVerificationCodes");

            migrationBuilder.DropColumn(
                name: "PendingEmail",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "PendingEmailExpiresAt",
                table: "AspNetUsers");

            migrationBuilder.AddCheckConstraint(
                name: "CK_EmailVerificationCodes_Purpose",
                table: "EmailVerificationCodes",
                sql: "[Purpose] IN (N'EmailVerification', N'PasswordReset')");
        }
    }
}
