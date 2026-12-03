using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonsutaPotaru.Migrations
{
    /// <summary>
    /// Refonte de l'inventaire : plus de dépôt ni de retrait, les achats se paient avec l'argent d'une sauvegarde stockée.
    /// Argent et PCo de chaque sauvegarde recopiés en colonnes (remplies au démarrage pour les sauvegardes existantes :
    /// <c>StoredSaveService.FillMoneyAsync</c>) ; le porte-monnaie et les objets du site disparaissent (vides au moment de la
    /// refonte, vérifié par l'utilisateur). Écrite à la main (<c>dotnet ef</c> absent).
    /// </summary>
    public partial class PayWithSaves : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "OwnedItems");
            migrationBuilder.DropTable(name: "Wallets");

            migrationBuilder.AddColumn<long>(
                name: "Money",
                table: "StoredSaves",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BattlePoints",
                table: "StoredSaves",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "Money", table: "StoredSaves");
            migrationBuilder.DropColumn(name: "BattlePoints", table: "StoredSaves");

            migrationBuilder.CreateTable(
                name: "Wallets",
                columns: table => new
                {
                    OwnerId = table.Column<string>(type: "TEXT", nullable: false),
                    Money = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wallets", x => x.OwnerId);
                    table.ForeignKey(
                        name: "FK_Wallets_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OwnedItems",
                columns: table => new
                {
                    OwnerId = table.Column<string>(type: "TEXT", nullable: false),
                    ItemId = table.Column<int>(type: "INTEGER", nullable: false),
                    Count = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OwnedItems", x => new { x.OwnerId, x.ItemId });
                    table.ForeignKey(
                        name: "FK_OwnedItems_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }
    }
}
