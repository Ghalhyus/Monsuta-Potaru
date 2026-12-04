using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MonsutaPotaru.Migrations
{
    /// <inheritdoc />
    public partial class StorageGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "StorageGroupId",
                table: "LivingDexes",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StorageGroupId",
                table: "BankPokemon",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StorageGroups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    OwnerId = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageGroups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StorageGroups_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LivingDexes_StorageGroupId",
                table: "LivingDexes",
                column: "StorageGroupId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankPokemon_StorageGroupId",
                table: "BankPokemon",
                column: "StorageGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_StorageGroups_OwnerId_Name",
                table: "StorageGroups",
                columns: new[] { "OwnerId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_BankPokemon_StorageGroups_StorageGroupId",
                table: "BankPokemon",
                column: "StorageGroupId",
                principalTable: "StorageGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_LivingDexes_StorageGroups_StorageGroupId",
                table: "LivingDexes",
                column: "StorageGroupId",
                principalTable: "StorageGroups",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BankPokemon_StorageGroups_StorageGroupId",
                table: "BankPokemon");

            migrationBuilder.DropForeignKey(
                name: "FK_LivingDexes_StorageGroups_StorageGroupId",
                table: "LivingDexes");

            migrationBuilder.DropTable(
                name: "StorageGroups");

            migrationBuilder.DropIndex(
                name: "IX_LivingDexes_StorageGroupId",
                table: "LivingDexes");

            migrationBuilder.DropIndex(
                name: "IX_BankPokemon_StorageGroupId",
                table: "BankPokemon");

            migrationBuilder.DropColumn(
                name: "StorageGroupId",
                table: "LivingDexes");

            migrationBuilder.DropColumn(
                name: "StorageGroupId",
                table: "BankPokemon");
        }
    }
}
