using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonsutaPotaru.Migrations
{
    /// <summary>
    /// GTS : une offre demande un à trois Pokémon (table GtsWishes) au lieu d'un seul (colonnes Wanted… de GtsPokemon).
    /// La demande de chaque offre existante devient sa première ligne de GtsWishes ; le retour remet la première demande
    /// dans les colonnes. Écrite à la main (dotnet-ef absent du poste) ; le modèle et les données sont vérifiés par
    /// MigrationsTests.
    /// </summary>
    public partial class GtsWishes : Migration
    {
        private static readonly string[] OldColumns =
            ["WantedGender", "WantedLegalOnly", "WantedMaxLevel", "WantedMinLevel", "WantedShiny", "WantedSpecies"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GtsWishes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GtsPokemonId = table.Column<int>(type: "INTEGER", nullable: false),
                    Species = table.Column<ushort>(type: "INTEGER", nullable: false),
                    MinLevel = table.Column<byte>(type: "INTEGER", nullable: true),
                    MaxLevel = table.Column<byte>(type: "INTEGER", nullable: true),
                    Gender = table.Column<byte>(type: "INTEGER", nullable: true),
                    Shiny = table.Column<bool>(type: "INTEGER", nullable: true),
                    LegalOnly = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GtsWishes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GtsWishes_GtsPokemon_GtsPokemonId",
                        column: x => x.GtsPokemonId,
                        principalTable: "GtsPokemon",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GtsWishes_GtsPokemonId",
                table: "GtsWishes",
                column: "GtsPokemonId");

            migrationBuilder.CreateIndex(
                name: "IX_GtsWishes_Species",
                table: "GtsWishes",
                column: "Species");

            // La demande de chaque offre (ou case de la boîte de réception) devient sa première demande.
            migrationBuilder.Sql("""
                INSERT INTO GtsWishes (GtsPokemonId, Species, MinLevel, MaxLevel, Gender, Shiny, LegalOnly)
                SELECT Id, WantedSpecies, WantedMinLevel, WantedMaxLevel, WantedGender, WantedShiny, WantedLegalOnly FROM GtsPokemon;
                """);

            foreach (var column in OldColumns)
                migrationBuilder.DropColumn(name: column, table: "GtsPokemon");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(name: "WantedGender", table: "GtsPokemon", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<bool>(name: "WantedLegalOnly", table: "GtsPokemon", type: "INTEGER", nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<byte>(name: "WantedMaxLevel", table: "GtsPokemon", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<byte>(name: "WantedMinLevel", table: "GtsPokemon", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<bool>(name: "WantedShiny", table: "GtsPokemon", type: "INTEGER", nullable: true);
            migrationBuilder.AddColumn<ushort>(name: "WantedSpecies", table: "GtsPokemon", type: "INTEGER", nullable: false, defaultValue: (ushort)0);

            // Retour : seule la première demande de chaque offre reste (les autres sont perdues).
            migrationBuilder.Sql("""
                UPDATE GtsPokemon SET
                    WantedSpecies = COALESCE((SELECT w.Species FROM GtsWishes w WHERE w.GtsPokemonId = GtsPokemon.Id ORDER BY w.Id LIMIT 1), 0),
                    WantedMinLevel = (SELECT w.MinLevel FROM GtsWishes w WHERE w.GtsPokemonId = GtsPokemon.Id ORDER BY w.Id LIMIT 1),
                    WantedMaxLevel = (SELECT w.MaxLevel FROM GtsWishes w WHERE w.GtsPokemonId = GtsPokemon.Id ORDER BY w.Id LIMIT 1),
                    WantedGender = (SELECT w.Gender FROM GtsWishes w WHERE w.GtsPokemonId = GtsPokemon.Id ORDER BY w.Id LIMIT 1),
                    WantedShiny = (SELECT w.Shiny FROM GtsWishes w WHERE w.GtsPokemonId = GtsPokemon.Id ORDER BY w.Id LIMIT 1),
                    WantedLegalOnly = COALESCE((SELECT w.LegalOnly FROM GtsWishes w WHERE w.GtsPokemonId = GtsPokemon.Id ORDER BY w.Id LIMIT 1), 0);
                """);

            migrationBuilder.DropTable(name: "GtsWishes");
        }
    }
}
