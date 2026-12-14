using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdoptionUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdoptionUpdates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationId = table.Column<int>(type: "int", nullable: false),
                    AuthorId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Milestone = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Note = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    PhotoUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdoptionUpdates", x => x.Id);
                    table.CheckConstraint("CK_AdoptionUpdates_Milestone", "[Milestone] IN (N'JustSharing', N'FirstWeek', N'VetCheckup', N'OneMonth', N'Anniversary')");
                    table.ForeignKey(
                        name: "FK_AdoptionUpdates_AdoptionConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "AdoptionConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AdoptionUpdates_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionUpdates_AuthorId",
                table: "AdoptionUpdates",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionUpdates_ConversationId_CreatedAt",
                table: "AdoptionUpdates",
                columns: new[] { "ConversationId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdoptionUpdates");
        }
    }
}
