using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyHub.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddListingDetailsAndRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Details",
                table: "Properties",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Request",
                table: "Enquiries",
                type: "jsonb",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Details",
                table: "Properties");

            migrationBuilder.DropColumn(
                name: "Request",
                table: "Enquiries");
        }
    }
}
