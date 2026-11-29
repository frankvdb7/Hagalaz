using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSmithingDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "skills_smithing_bar_definitions",
                columns: table => new
                {
                    bar_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    display_order = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    required_smithing_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    smelting_experience = table.Column<decimal>(type: "decimal(11,2)", precision: 11, scale: 2, nullable: false),
                    forging_experience = table.Column<decimal>(type: "decimal(11,2)", precision: 11, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.bar_id);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_smithing_forging_options",
                columns: table => new
                {
                    bar_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    position = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    product_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: true),
                    product_count = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    required_smithing_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    required_bar_count = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.bar_id, x.position });
                    table.ForeignKey(
                        name: "FK_skills_smithing_forging_options_skills_smithing_bar_definiti~",
                        column: x => x.bar_id,
                        principalTable: "skills_smithing_bar_definitions",
                        principalColumn: "bar_id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_smithing_ore_requirements",
                columns: table => new
                {
                    bar_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    position = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    ore_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    ore_count = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.bar_id, x.position });
                    table.ForeignKey(
                        name: "FK_skills_smithing_ore_requirements_skills_smithing_bar_definit~",
                        column: x => x.bar_id,
                        principalTable: "skills_smithing_bar_definitions",
                        principalColumn: "bar_id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "skills_smithing_forging_options");

            migrationBuilder.DropTable(
                name: "skills_smithing_ore_requirements");

            migrationBuilder.DropTable(
                name: "skills_smithing_bar_definitions");
        }
    }
}
