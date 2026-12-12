using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PropertyHub.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPropertyVideos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DemoVideo",
                table: "Properties",
                type: "integer",
                nullable: true);

            // Add matching previews to existing demo rows while preserving their original data.
            migrationBuilder.Sql(
                """
                UPDATE "Properties"
                SET "DemoVideo" = "DemoImage"
                WHERE "DemoNumber" BETWEEN 1 AND 100
                  AND ("DemoNumber" - 1) % 4 = 0
                  AND "DemoImage" BETWEEN 0 AND 5;
                """);

            migrationBuilder.CreateTable(
                name: "Videos",
                columns: table => new
                {
                    PropertyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Data = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Videos", x => x.PropertyId);
                    table.ForeignKey(
                        name: "FK_Videos_Properties_PropertyId",
                        column: x => x.PropertyId,
                        principalTable: "Properties",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Videos");

            migrationBuilder.DropColumn(
                name: "DemoVideo",
                table: "Properties");
        }
    }
}
