using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddConstructionChairProducts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "placed_object_id",
                table: "skills_construction_furniture",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<ushort>(
                name: "preview_item_id",
                table: "skills_construction_furniture",
                type: "smallint(6) unsigned",
                nullable: false,
                defaultValue: (ushort)0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "placed_object_id",
                table: "skills_construction_furniture");

            migrationBuilder.DropColumn(
                name: "preview_item_id",
                table: "skills_construction_furniture");
        }
    }
}
