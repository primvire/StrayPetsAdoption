using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChatMessageVideo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "VideoUrl",
                table: "ChatMessages",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "VideoUrl",
                table: "ChatMessages");
        }
    }
}
