using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financeiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DepositoOrigemImportacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OrigemImportacao",
                table: "DepositoCofrinho",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DepositoCofrinho_OrigemImportacao",
                table: "DepositoCofrinho",
                column: "OrigemImportacao",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DepositoCofrinho_OrigemImportacao",
                table: "DepositoCofrinho");

            migrationBuilder.DropColumn(
                name: "OrigemImportacao",
                table: "DepositoCofrinho");
        }
    }
}
