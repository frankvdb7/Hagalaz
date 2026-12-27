using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddActivePrayerDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "skills_active_prayer_definitions",
                columns: table => new
                {
                    prayer_book = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    slot_index = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    prayer_key = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    base_drain_interval_ms = table.Column<int>(type: "int(11)", nullable: false),
                    activation_bit = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.prayer_book, x.slot_index });
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateTable(
                name: "skills_active_prayer_deactivations",
                columns: table => new
                {
                    prayer_book = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false),
                    slot_index = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    deactivates_slot_index = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => new { x.prayer_book, x.slot_index, x.deactivates_slot_index });
                    table.ForeignKey(
                        name: "FK_skills_active_prayer_deactivations_definition",
                        columns: x => new { x.prayer_book, x.slot_index },
                        principalTable: "skills_active_prayer_definitions",
                        principalColumns: new[] { "prayer_book", "slot_index" },
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");

            migrationBuilder.CreateIndex(
                name: "UX_skills_active_prayer_definitions_book_activation_bit",
                table: "skills_active_prayer_definitions",
                columns: new[] { "prayer_book", "activation_bit" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_skills_active_prayer_definitions_book_key",
                table: "skills_active_prayer_definitions",
                columns: new[] { "prayer_book", "prayer_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "skills_active_prayer_deactivations");

            migrationBuilder.DropTable(
                name: "skills_active_prayer_definitions");
        }
    }
}
