using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hagalaz.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMagicMiscSpellDefinitions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "skills_magic_misc_spell_definitions",
                columns: table => new
                {
                    spell_id = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    required_level = table.Column<byte>(type: "tinyint(3) unsigned", nullable: false),
                    base_experience = table.Column<decimal>(type: "decimal(11,2)", precision: 11, scale: 2, nullable: false),
                    required_runes = table.Column<string>(type: "text", nullable: false),
                    required_rune_counts = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PRIMARY", x => x.spell_id);
                })
                .Annotation("MySQL:Charset", "utf8")
                .Annotation("Relational:Collation", "utf8mb4_0900_ai_ci");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "skills_magic_misc_spell_definitions");
        }
    }
}
