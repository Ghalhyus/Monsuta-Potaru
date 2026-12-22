using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonsutaPotaru.Migrations
{
    /// <inheritdoc />
    public partial class PokemonOwners : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Les souvenirs déjà là n'ont pas de compte : MemoryOwners.FillAsync les attribue au démarrage.
            migrationBuilder.DropPrimaryKey(
                name: "PK_TransferMemories",
                table: "TransferMemories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Gen3Memories",
                table: "Gen3Memories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Gen2Memories",
                table: "Gen2Memories");

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "TransferMemories",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "Gen3Memories",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "OwnerId",
                table: "Gen2Memories",
                type: "TEXT",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TransferMemories",
                table: "TransferMemories",
                columns: new[] { "OwnerId", "Fingerprint", "Generation" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Gen3Memories",
                table: "Gen3Memories",
                columns: new[] { "OwnerId", "Fingerprint" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Gen2Memories",
                table: "Gen2Memories",
                columns: new[] { "OwnerId", "Fingerprint" });

            migrationBuilder.CreateTable(
                name: "GivenPokemon",
                columns: table => new
                {
                    OwnerId = table.Column<string>(type: "TEXT", nullable: false),
                    Fingerprint = table.Column<string>(type: "TEXT", nullable: false),
                    HolderId = table.Column<string>(type: "TEXT", nullable: false),
                    CurrentFingerprint = table.Column<string>(type: "TEXT", nullable: false),
                    GivenAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GivenPokemon", x => new { x.OwnerId, x.Fingerprint });
                    table.ForeignKey(
                        name: "FK_GivenPokemon_AspNetUsers_HolderId",
                        column: x => x.HolderId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GivenPokemon_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SaveConflicts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    StoredSaveId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClaimantId = table.Column<string>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    PlayTimeSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    At = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaveConflicts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SaveConflicts_AspNetUsers_ClaimantId",
                        column: x => x.ClaimantId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SaveConflicts_StoredSaves_StoredSaveId",
                        column: x => x.StoredSaveId,
                        principalTable: "StoredSaves",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GivenPokemon_HolderId_CurrentFingerprint",
                table: "GivenPokemon",
                columns: new[] { "HolderId", "CurrentFingerprint" });

            migrationBuilder.CreateIndex(
                name: "IX_SaveConflicts_ClaimantId",
                table: "SaveConflicts",
                column: "ClaimantId");

            migrationBuilder.CreateIndex(
                name: "IX_SaveConflicts_StoredSaveId_ClaimantId",
                table: "SaveConflicts",
                columns: new[] { "StoredSaveId", "ClaimantId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GivenPokemon");

            migrationBuilder.DropTable(
                name: "SaveConflicts");

            // Un même souvenir peut être chez deux comptes : un seul reste, la clé redevient l'empreinte.
            migrationBuilder.Sql("DELETE FROM Gen2Memories WHERE rowid NOT IN (SELECT MIN(rowid) FROM Gen2Memories GROUP BY Fingerprint);");
            migrationBuilder.Sql("DELETE FROM Gen3Memories WHERE rowid NOT IN (SELECT MIN(rowid) FROM Gen3Memories GROUP BY Fingerprint);");
            migrationBuilder.Sql("DELETE FROM TransferMemories WHERE rowid NOT IN (SELECT MIN(rowid) FROM TransferMemories GROUP BY Fingerprint, Generation);");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TransferMemories",
                table: "TransferMemories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Gen3Memories",
                table: "Gen3Memories");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Gen2Memories",
                table: "Gen2Memories");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "TransferMemories");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Gen3Memories");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "Gen2Memories");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TransferMemories",
                table: "TransferMemories",
                columns: new[] { "Fingerprint", "Generation" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Gen3Memories",
                table: "Gen3Memories",
                column: "Fingerprint");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Gen2Memories",
                table: "Gen2Memories",
                column: "Fingerprint");
        }
    }
}
