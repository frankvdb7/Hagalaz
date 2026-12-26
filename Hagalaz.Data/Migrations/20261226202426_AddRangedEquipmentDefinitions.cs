using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRangedEquipmentDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "combat_ranged_ammo_definitions",
                columns: table => new
                {
                    item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    ammo_kind = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    family = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    standard_tier = table.Column<byte>(type: "tinyint(3) unsigned", nullable: true),
                    activation_chance = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.item_id);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "combat_ranged_compatibility_profiles",
                columns: table => new
                {
                    profile_id = table.Column<int>(type: "int(11)", nullable: false),
                    name = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    weapon_kind = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    max_standard_tier = table.Column<byte>(type: "tinyint(3) unsigned", nullable: true),
                    self_ammo_family = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.profile_id);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "combat_ranged_compatibility_profile_exceptions",
                columns: table => new
                {
                    profile_id = table.Column<int>(type: "int(11)", nullable: false),
                    ammo_family = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.profile_id, x.ammo_family });
                    table.ForeignKey(
                        name: "FK_combat_ranged_compatibility_profile_exceptions_combat_ranged~",
                        column: x => x.profile_id,
                        principalTable: "combat_ranged_compatibility_profiles",
                        principalColumn: "profile_id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "combat_ranged_compatibility_profile_weapons",
                columns: table => new
                {
                    weapon_item_id = table.Column<ushort>(type: "smallint(6) unsigned", nullable: false),
                    profile_id = table.Column<int>(type: "int(11)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.weapon_item_id);
                    table.ForeignKey(
                        name: "FK_combat_ranged_compatibility_profile_weapons_combat_ranged_co~",
                        column: x => x.profile_id,
                        principalTable: "combat_ranged_compatibility_profiles",
                        principalColumn: "profile_id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateIndex(
                name: "IX_combat_ranged_compatibility_profile_weapons_profile_id",
                table: "combat_ranged_compatibility_profile_weapons",
                column: "profile_id");

            migrationBuilder.CreateIndex(
                name: "UX_combat_ranged_compatibility_profiles_name",
                table: "combat_ranged_compatibility_profiles",
                column: "name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "combat_ranged_ammo_definitions");

            migrationBuilder.DropTable(
                name: "combat_ranged_compatibility_profile_exceptions");

            migrationBuilder.DropTable(
                name: "combat_ranged_compatibility_profile_weapons");

            migrationBuilder.DropTable(
                name: "combat_ranged_compatibility_profiles");
        }
    }
}
