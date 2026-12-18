using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRescueAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RescueAlerts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Species = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Urgency = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ConditionSummary = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    City = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Barangay = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Landmark = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    PhotoUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    ReporterName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    GuardianContact = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    ReportedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ClaimedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ClaimedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ResolutionNotes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RescueAlerts", x => x.Id);
                    table.CheckConstraint("CK_RescueAlerts_Status", "[Status] IN (N'Open', N'InProgress', N'Rescued', N'Closed')");
                    table.CheckConstraint("CK_RescueAlerts_Urgency", "[Urgency] IN (N'Low', N'Moderate', N'Urgent', N'Critical')");
                    table.ForeignKey(
                        name: "FK_RescueAlerts_AspNetUsers_ClaimedByUserId",
                        column: x => x.ClaimedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RescueAlerts_AspNetUsers_ReportedByUserId",
                        column: x => x.ReportedByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RescueAlerts_City",
                table: "RescueAlerts",
                column: "City");

            migrationBuilder.CreateIndex(
                name: "IX_RescueAlerts_ClaimedByUserId",
                table: "RescueAlerts",
                column: "ClaimedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RescueAlerts_ReportedByUserId",
                table: "RescueAlerts",
                column: "ReportedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_RescueAlerts_Status_CreatedAt",
                table: "RescueAlerts",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RescueAlerts");
        }
    }
}
