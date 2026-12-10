using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Financeiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Cofrinhos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Nome",
                table: "Cofrinho",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                collation: "utf8mb4_uca1400_ai_ci",
                oldClrType: typeof(string),
                oldType: "varchar(100)",
                oldMaxLength: 100)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "Cofrinho",
                columns: new[] { "Id", "Ativo", "CriadoEm", "Meta", "Nome", "Objetivo", "SaldoInicial", "Titular" },
                values: new object[,]
                {
                    { 1, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Cofrinho Ari - Dia a dia", null, 0m, 1 },
                    { 2, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Cofrinho Ari - Cartão", null, 0m, 1 },
                    { 3, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Cofrinho Ari - Guardado", null, 0m, 1 },
                    { 4, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Cofrinho Asafe - Carro", null, 0m, 2 },
                    { 5, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Cofrinho Asafe - Escondido", null, 0m, 2 },
                    { 6, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Compartilhado 1", null, 0m, 3 },
                    { 7, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Cofrinho Nubank", null, 0m, 2 },
                    { 8, true, new DateTime(2026, 12, 10, 0, 0, 0, 0, DateTimeKind.Utc), 0m, "Cofrinho Compartilhado 2", null, 0m, 3 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cofrinho_Nome",
                table: "Cofrinho",
                column: "Nome",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Cofrinho_Nome",
                table: "Cofrinho");

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                table: "Cofrinho",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.AlterColumn<string>(
                name: "Nome",
                table: "Cofrinho",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(100)",
                oldMaxLength: 100,
                oldCollation: "utf8mb4_uca1400_ai_ci")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
