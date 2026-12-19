using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonsutaPotaru.Migrations
{
    /// <summary>
    /// Jeu où chaque Pokémon a été capturé, pour la règle des living dex (jeu plus récent que celui de la sauvegarde : il ne
    /// compte pas). Lignes existantes remplies au démarrage par BankService.FillOriginVersionsAsync (repère : null).
    /// </summary>
    public partial class OriginVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OriginVersion",
                table: "BankPokemon",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OriginVersion",
                table: "BankPokemon");
        }
    }
}
