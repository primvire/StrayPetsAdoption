using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdoptionChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdoptionConversations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AdoptionApplicationId = table.Column<int>(type: "int", nullable: false),
                    PetId = table.Column<int>(type: "int", nullable: false),
                    AdopterId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    RescuerId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastMessageAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdoptionConversations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdoptionConversations_AdoptionApplications_AdoptionApplicationId",
                        column: x => x.AdoptionApplicationId,
                        principalTable: "AdoptionApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionConversations_AspNetUsers_AdopterId",
                        column: x => x.AdopterId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionConversations_AspNetUsers_RescuerId",
                        column: x => x.RescuerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AdoptionConversations_Pets_PetId",
                        column: x => x.PetId,
                        principalTable: "Pets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversationId = table.Column<int>(type: "int", nullable: false),
                    SenderId = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    Body = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ImageUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ClientMessageId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsRead = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ChatMessages_AdoptionConversations_ConversationId",
                        column: x => x.ConversationId,
                        principalTable: "AdoptionConversations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessages_AspNetUsers_SenderId",
                        column: x => x.SenderId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionConversations_AdopterId_LastMessageAt",
                table: "AdoptionConversations",
                columns: new[] { "AdopterId", "LastMessageAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionConversations_AdoptionApplicationId",
                table: "AdoptionConversations",
                column: "AdoptionApplicationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionConversations_PetId",
                table: "AdoptionConversations",
                column: "PetId");

            migrationBuilder.CreateIndex(
                name: "IX_AdoptionConversations_RescuerId_LastMessageAt",
                table: "AdoptionConversations",
                columns: new[] { "RescuerId", "LastMessageAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_ConversationId_ClientMessageId",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "ClientMessageId" },
                unique: true,
                filter: "[ClientMessageId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_ConversationId_Id",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_ConversationId_IsRead",
                table: "ChatMessages",
                columns: new[] { "ConversationId", "IsRead" });

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_SenderId",
                table: "ChatMessages",
                column: "SenderId");

            // Adoptions approved before chat existed get their conversation and welcome message now.
            // The text is copied here so this migration does not change if the app's welcome text does.
            migrationBuilder.Sql(
                """
                INSERT INTO AdoptionConversations (AdoptionApplicationId, PetId, AdopterId, RescuerId, CreatedAt, LastMessageAt)
                SELECT a.Id, a.PetId, a.AdopterId, p.RescuerId, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET()
                FROM AdoptionApplications a
                JOIN Pets p ON p.Id = a.PetId
                WHERE a.Status = 'Approved'
                  AND NOT EXISTS (SELECT 1 FROM AdoptionConversations c WHERE c.AdoptionApplicationId = a.Id);
                """);

            migrationBuilder.Sql(
                """
                INSERT INTO ChatMessages (ConversationId, SenderId, Body, ImageUrl, ClientMessageId, SentAt, IsRead)
                SELECT c.Id, NULL, N'Congratulations on the adoption! Use this chat to arrange the handover: agree on a day, time and a safe, public meeting place, and ask about food, vaccinations and medicines. Never send money before you meet.', NULL, NULL, c.CreatedAt, 1
                FROM AdoptionConversations c
                WHERE NOT EXISTS (SELECT 1 FROM ChatMessages m WHERE m.ConversationId = c.Id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ChatMessages");

            migrationBuilder.DropTable(
                name: "AdoptionConversations");
        }
    }
}
