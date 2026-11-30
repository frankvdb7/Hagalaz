using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddThievingDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "skills_thieving_pickpocket_definitions",
                columns: table => new
                {
                    definition_id = table.Column<int>(type: "int(11)", nullable: false),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    experience = table.Column<decimal>(type: "decimal(11,2)", precision: 11, scale: 2, nullable: false),
                    failure_damage = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    extra_loot_thieving_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    extra_loot_agility_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.definition_id);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_thieving_stall_definitions",
                columns: table => new
                {
                    definition_id = table.Column<int>(type: "int(11)", nullable: false),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    experience = table.Column<decimal>(type: "decimal(11,2)", precision: 11, scale: 2, nullable: false),
                    respawn_ticks = table.Column<int>(type: "int(11)", nullable: false),
                    npc_owner_id = table.Column<short>(type: "smallint(6)", nullable: false),
                    empty_game_object_id = table.Column<int>(type: "int(11)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.definition_id);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_thieving_pickpocket_npcs",
                columns: table => new
                {
                    definition_id = table.Column<int>(type: "int(11)", nullable: false),
                    npc_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.definition_id, x.npc_id });
                    table.ForeignKey(
                        name: "FK_skills_thieving_pickpocket_npcs_skills_thieving_pickpocket_d~",
                        column: x => x.definition_id,
                        principalTable: "skills_thieving_pickpocket_definitions",
                        principalColumn: "definition_id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_thieving_stall_game_objects",
                columns: table => new
                {
                    definition_id = table.Column<int>(type: "int(11)", nullable: false),
                    game_object_id = table.Column<int>(type: "int(11)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.definition_id, x.game_object_id });
                    table.ForeignKey(
                        name: "FK_skills_thieving_stall_game_objects_skills_thieving_stall_def~",
                        column: x => x.definition_id,
                        principalTable: "skills_thieving_stall_definitions",
                        principalColumn: "definition_id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateIndex(
                name: "IX_skills_thieving_pickpocket_npcs_npc_id",
                table: "skills_thieving_pickpocket_npcs",
                column: "npc_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_skills_thieving_stall_game_objects_game_object_id",
                table: "skills_thieving_stall_game_objects",
                column: "game_object_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "skills_thieving_pickpocket_npcs");

            migrationBuilder.DropTable(
                name: "skills_thieving_stall_game_objects");

            migrationBuilder.DropTable(
                name: "skills_thieving_pickpocket_definitions");

            migrationBuilder.DropTable(
                name: "skills_thieving_stall_definitions");
        }
    }
}
