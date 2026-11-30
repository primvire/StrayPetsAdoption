using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddVerificationAndModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_Role",
                table: "AspNetUsers");

            // RescuerShelter is split: every existing account becomes an individual Rescuer.
            // The Shelter role is created by the startup seeder.
            migrationBuilder.Sql("UPDATE AspNetUsers SET Role = N'Rescuer' WHERE Role = N'RescuerShelter';");
            migrationBuilder.Sql("""
                UPDATE AspNetRoles SET Name = N'Rescuer', NormalizedName = N'RESCUER'
                WHERE NormalizedName = N'RESCUERSHELTER';
                """);

            migrationBuilder.AddColumn<string>(
                name: "IdRejectionReason",
                table: "AspNetUsers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "IdReviewedAt",
                table: "AspNetUsers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdReviewedByAdminId",
                table: "AspNetUsers",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdVerificationStatus",
                table: "AspNetUsers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<string>(
                name: "ShelterCertificateFileName",
                table: "AspNetUsers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShelterName",
                table: "AspNetUsers",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShelterRejectionReason",
                table: "AspNetUsers",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ShelterReviewedAt",
                table: "AspNetUsers",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShelterReviewedByAdminId",
                table: "AspNetUsers",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShelterVerificationStatus",
                table: "AspNetUsers",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "ValidIdFileName",
                table: "AspNetUsers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ModerationLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdminId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    TargetUserId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    PetId = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModerationLogs", x => x.Id);
                    table.CheckConstraint("CK_ModerationLogs_Action", "[Action] IN (N'UserSuspended', N'UserReinstated', N'ListingEdited', N'ListingRemoved', N'ListingRestored', N'ValidIdApproved', N'ValidIdRejected', N'ShelterApproved', N'ShelterRejected')");
                    table.ForeignKey(
                        name: "FK_ModerationLogs_AspNetUsers_AdminId",
                        column: x => x.AdminId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationLogs_AspNetUsers_TargetUserId",
                        column: x => x.TargetUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModerationLogs_Pets_PetId",
                        column: x => x.PetId,
                        principalTable: "Pets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_IdReviewedByAdminId",
                table: "AspNetUsers",
                column: "IdReviewedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_IdVerificationStatus",
                table: "AspNetUsers",
                column: "IdVerificationStatus");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_ShelterReviewedByAdminId",
                table: "AspNetUsers",
                column: "ShelterReviewedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_ShelterVerificationStatus",
                table: "AspNetUsers",
                column: "ShelterVerificationStatus");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetUsers_IdVerificationStatus",
                table: "AspNetUsers",
                sql: "[IdVerificationStatus] IN (N'Pending', N'Approved', N'Rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetUsers_Role",
                table: "AspNetUsers",
                sql: "[Role] IN (N'Adopter', N'Rescuer', N'Shelter')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetUsers_ShelterVerificationStatus",
                table: "AspNetUsers",
                sql: "[ShelterVerificationStatus] IN (N'None', N'Pending', N'Approved', N'Rejected')");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationLogs_AdminId",
                table: "ModerationLogs",
                column: "AdminId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationLogs_PetId",
                table: "ModerationLogs",
                column: "PetId");

            migrationBuilder.CreateIndex(
                name: "IX_ModerationLogs_TargetUserId",
                table: "ModerationLogs",
                column: "TargetUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_AspNetUsers_IdReviewedByAdminId",
                table: "AspNetUsers",
                column: "IdReviewedByAdminId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_AspNetUsers_ShelterReviewedByAdminId",
                table: "AspNetUsers",
                column: "ShelterReviewedByAdminId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_AspNetUsers_IdReviewedByAdminId",
                table: "AspNetUsers");

            migrationBuilder.DropForeignKey(
                name: "FK_AspNetUsers_AspNetUsers_ShelterReviewedByAdminId",
                table: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "ModerationLogs");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_IdReviewedByAdminId",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_IdVerificationStatus",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_ShelterReviewedByAdminId",
                table: "AspNetUsers");

            migrationBuilder.DropIndex(
                name: "IX_AspNetUsers_ShelterVerificationStatus",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_IdVerificationStatus",
                table: "AspNetUsers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_Role",
                table: "AspNetUsers");

            // Merge both roles back into RescuerShelter.
            migrationBuilder.Sql("UPDATE AspNetUsers SET Role = N'RescuerShelter' WHERE Role IN (N'Rescuer', N'Shelter');");
            migrationBuilder.Sql("""
                INSERT INTO AspNetUserRoles (UserId, RoleId)
                SELECT ur.UserId, rescuer.Id
                FROM AspNetUserRoles ur
                JOIN AspNetRoles shelter ON shelter.Id = ur.RoleId AND shelter.NormalizedName = N'SHELTER'
                CROSS JOIN AspNetRoles rescuer
                WHERE rescuer.NormalizedName = N'RESCUER'
                    AND NOT EXISTS (
                        SELECT 1 FROM AspNetUserRoles x WHERE x.UserId = ur.UserId AND x.RoleId = rescuer.Id);
                DELETE FROM AspNetRoles WHERE NormalizedName = N'SHELTER';
                UPDATE AspNetRoles SET Name = N'RescuerShelter', NormalizedName = N'RESCUERSHELTER'
                WHERE NormalizedName = N'RESCUER';
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_AspNetUsers_ShelterVerificationStatus",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IdRejectionReason",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IdReviewedAt",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IdReviewedByAdminId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "IdVerificationStatus",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ShelterCertificateFileName",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ShelterName",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ShelterRejectionReason",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ShelterReviewedAt",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ShelterReviewedByAdminId",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ShelterVerificationStatus",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "ValidIdFileName",
                table: "AspNetUsers");

            migrationBuilder.AddCheckConstraint(
                name: "CK_AspNetUsers_Role",
                table: "AspNetUsers",
                sql: "[Role] IN (N'Adopter', N'RescuerShelter')");
        }
    }
}
