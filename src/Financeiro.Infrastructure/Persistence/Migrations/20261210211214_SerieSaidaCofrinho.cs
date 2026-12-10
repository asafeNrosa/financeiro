using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financeiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SerieSaidaCofrinho : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CofrinhoId",
                table: "SerieSaida",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PessoaCofrinhoCompartilhado",
                table: "SerieSaida",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SerieSaida_CofrinhoId",
                table: "SerieSaida",
                column: "CofrinhoId");

            migrationBuilder.AddForeignKey(
                name: "FK_SerieSaida_Cofrinho_CofrinhoId",
                table: "SerieSaida",
                column: "CofrinhoId",
                principalTable: "Cofrinho",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SerieSaida_Cofrinho_CofrinhoId",
                table: "SerieSaida");

            migrationBuilder.DropIndex(
                name: "IX_SerieSaida_CofrinhoId",
                table: "SerieSaida");

            migrationBuilder.DropColumn(
                name: "CofrinhoId",
                table: "SerieSaida");

            migrationBuilder.DropColumn(
                name: "PessoaCofrinhoCompartilhado",
                table: "SerieSaida");
        }
    }
}
