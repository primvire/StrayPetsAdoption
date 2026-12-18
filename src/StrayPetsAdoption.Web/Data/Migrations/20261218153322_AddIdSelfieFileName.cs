using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrayPetsAdoption.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIdSelfieFileName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdSelfieFileName",
                table: "AspNetUsers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IdSelfieFileName",
                table: "AspNetUsers");
        }
    }
}
