using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonsutaPotaru.Migrations
{
    /// <summary>
    /// Vrai jeu d'origine des Pokémon de la 1re et de la 2e génération (Rouge, Bleu, Or, Argent…), par empreinte : la
    /// 2e génération ne le note pas, et de la 3e à la 6e un Pokémon transféré prend le jeu d'arrivée. Remplie au démarrage
    /// pour les sauvegardes déjà stockées (PokemonOrigins.FillAsync).
    /// </summary>
    public partial class PokemonOrigins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PokemonOrigins",
                columns: table => new
                {
                    Fingerprint = table.Column<string>(type: "TEXT", nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    GameName = table.Column<string>(type: "TEXT", nullable: false),
                    RecordedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PokemonOrigins", x => x.Fingerprint);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PokemonOrigins");
        }
    }
}
