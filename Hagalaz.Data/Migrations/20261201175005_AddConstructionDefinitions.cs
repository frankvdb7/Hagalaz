using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddConstructionDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "skills_construction_furniture",
                columns: table => new
                {
                    furniture_key = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    plank_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    plank_count = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    nail_item_ids = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    nail_count = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    hammer_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    saw_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    experience = table.Column<decimal>(type: "decimal(11,2)", precision: 11, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.furniture_key);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_construction_rooms",
                columns: table => new
                {
                    room_key = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    coin_cost = table.Column<int>(type: "int(11)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.room_key);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "skills_construction_furniture");

            migrationBuilder.DropTable(
                name: "skills_construction_rooms");
        }
    }
}
