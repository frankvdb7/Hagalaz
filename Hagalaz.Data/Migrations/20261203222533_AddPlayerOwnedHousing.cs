using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPlayerOwnedHousing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "characters_houses",
                columns: table => new
                {
                    master_id = table.Column<uint>(type: "int(11) unsigned", nullable: false),
                    plot_data = table.Column<string>(type: "json", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.master_id);
                    table.ForeignKey(
                        name: "fk_characters_houses_master_id",
                        column: x => x.master_id,
                        principalTable: "characters",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_construction_furniture",
                columns: table => new
                {
                    furniture_key = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    placed_object_id = table.Column<int>(type: "int", nullable: false),
                    preview_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    nail_item_ids = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false),
                    nail_count = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    hammer_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    saw_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    hotspot_group = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false, defaultValue: "Chair"),
                    predecessor_key = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true),
                    flatpack_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    flatpack_level_limit = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    required_cooking_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    companion_object_id = table.Column<int>(type: "int", nullable: false),
                    experience = table.Column<decimal>(type: "decimal(11,2)", precision: 11, scale: 2, nullable: false),
                    content = table.Column<string>(type: "json", nullable: false)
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
                    display_name = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true),
                    template_source_x = table.Column<int>(type: "int", nullable: true),
                    template_source_y = table.Column<int>(type: "int", nullable: true),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    coin_cost = table.Column<int>(type: "int(11)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.room_key);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_construction_progression",
                columns: table => new
                {
                    id = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    house_price = table.Column<int>(type: "int", nullable: false),
                    initial_plot_width = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    initial_room_limit = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    plot_widths = table.Column<string>(type: "json", nullable: false),
                    room_limits = table.Column<string>(type: "json", nullable: false),
                    house_content = table.Column<string>(type: "json", nullable: false)
                },
                constraints: table => table.PrimaryKey("PRIMARY", x => x.id))
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_construction_kitchen_content",
                columns: table => new
                {
                    id = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    content = table.Column<string>(type: "json", nullable: false)
                },
                constraints: table => table.PrimaryKey("PRIMARY", x => x.id))
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_construction_hotspots",
                columns: table => new
                {
                    room_key = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    hotspot_key = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    furniture_group = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    primary_marker_id = table.Column<int>(type: "int", nullable: false),
                    companion_marker_id = table.Column<int>(type: "int", nullable: true),
                    corner_marker_id = table.Column<int>(type: "int", nullable: true),
                    additional_marker_ids = table.Column<string>(type: "json", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.room_key, x.hotspot_key });
                    table.ForeignKey(
                        name: "fk_construction_hotspot_room",
                        column: x => x.room_key,
                        principalTable: "skills_construction_rooms",
                        principalColumn: "room_key",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_construction_furniture_ingredients",
                columns: table => new
                {
                    furniture_key = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    ingredient_order = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    item_count = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.furniture_key, x.ingredient_order });
                    table.ForeignKey(
                        name: "fk_construction_furniture_ingredient",
                        column: x => x.furniture_key,
                        principalTable: "skills_construction_furniture",
                        principalColumn: "furniture_key",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "characters_houses");

            migrationBuilder.DropTable(
                name: "skills_construction_furniture_ingredients");

            migrationBuilder.DropTable(
                name: "skills_construction_hotspots");

            migrationBuilder.DropTable(
                name: "skills_construction_rooms");

            migrationBuilder.DropTable(
                name: "skills_construction_progression");

            migrationBuilder.DropTable(
                name: "skills_construction_kitchen_content");

            migrationBuilder.DropTable(
                name: "skills_construction_furniture");
        }
    }
}
