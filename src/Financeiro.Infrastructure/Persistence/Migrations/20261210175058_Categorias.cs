using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Financeiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Categorias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Categoria",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Nome = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_uca1400_ai_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Ativa = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categoria", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "Categoria",
                columns: new[] { "Id", "Ativa", "CriadoEm", "Nome" },
                values: new object[,]
                {
                    { 1, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Casa" },
                    { 2, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Veículos" },
                    { 3, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Financiamento" },
                    { 4, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Renegociações" },
                    { 5, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Previdência & Seguros" },
                    { 6, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Assinaturas" },
                    { 7, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Igreja" },
                    { 8, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Missões" },
                    { 9, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Lazer" },
                    { 10, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Presentes" },
                    { 11, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Extras" },
                    { 12, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Saúde" },
                    { 13, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), "Alimentação" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_SerieSaida_CategoriaId",
                table: "SerieSaida",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_Saida_CategoriaId",
                table: "Saida",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_Categoria_Nome",
                table: "Categoria",
                column: "Nome",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Saida_Categoria_CategoriaId",
                table: "Saida",
                column: "CategoriaId",
                principalTable: "Categoria",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SerieSaida_Categoria_CategoriaId",
                table: "SerieSaida",
                column: "CategoriaId",
                principalTable: "Categoria",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Saida_Categoria_CategoriaId",
                table: "Saida");

            migrationBuilder.DropForeignKey(
                name: "FK_SerieSaida_Categoria_CategoriaId",
                table: "SerieSaida");

            migrationBuilder.DropTable(
                name: "Categoria");

            migrationBuilder.DropIndex(
                name: "IX_SerieSaida_CategoriaId",
                table: "SerieSaida");

            migrationBuilder.DropIndex(
                name: "IX_Saida_CategoriaId",
                table: "Saida");
        }
    }
}
