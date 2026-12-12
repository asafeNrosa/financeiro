using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financeiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FaturaPagamentoUnico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // D-41: o índice novo (que começa pelo CartaoId) é criado antes, para a chave estrangeira nunca ficar sem índice.
            migrationBuilder.CreateIndex(
                name: "IX_FaturaPagamento_CartaoId_MesReferencia",
                table: "FaturaPagamento",
                columns: new[] { "CartaoId", "MesReferencia" },
                unique: true);

            migrationBuilder.DropIndex(
                name: "IX_FaturaPagamento_CartaoId",
                table: "FaturaPagamento");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_FaturaPagamento_CartaoId",
                table: "FaturaPagamento",
                column: "CartaoId");

            migrationBuilder.DropIndex(
                name: "IX_FaturaPagamento_CartaoId_MesReferencia",
                table: "FaturaPagamento");
        }
    }
}
