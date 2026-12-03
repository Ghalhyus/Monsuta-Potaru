using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonsutaPotaru.Migrations
{
    /// <summary>
    /// « Dépôt / Retrait » sur les sauvegardes stockées : la trace « modifiée sur le serveur » retient qu'un Pokémon a été
    /// déposé ou retiré (<c>SaveModification.PokemonMoved</c>). Écrite à la main (<c>dotnet ef</c> absent).
    /// </summary>
    public partial class PokemonMoved : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PokemonMoved",
                table: "SaveModifications",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "PokemonMoved", table: "SaveModifications");
        }
    }
}
