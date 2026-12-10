using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financeiro.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Cartao",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Nome = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Pessoa = table.Column<int>(type: "int", nullable: false),
                    DiaFechamento = table.Column<int>(type: "int", nullable: true),
                    DiaVencimento = table.Column<int>(type: "int", nullable: true),
                    Ativo = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cartao", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Cofrinho",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Nome = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Titular = table.Column<int>(type: "int", nullable: false),
                    Objetivo = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SaldoInicial = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Meta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Ativo = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cofrinho", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Entrada",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Pessoa = table.Column<int>(type: "int", nullable: false),
                    Descricao = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OrigemImportacao = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entrada", x => x.Id);
                    table.CheckConstraint("CK_Entrada_Valor_Positivo", "`Valor` > 0");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Transferencia",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Descricao = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Sentido = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transferencia", x => x.Id);
                    table.CheckConstraint("CK_Transferencia_Valor_Positivo", "`Valor` > 0");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FaturaPagamento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CartaoId = table.Column<int>(type: "int", nullable: false),
                    MesReferencia = table.Column<DateOnly>(type: "date", nullable: false),
                    DataPagamento = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FaturaPagamento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FaturaPagamento_Cartao_CartaoId",
                        column: x => x.CartaoId,
                        principalTable: "Cartao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SerieSaida",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Descricao = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CategoriaId = table.Column<int>(type: "int", nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Forma = table.Column<int>(type: "int", nullable: false),
                    Pessoa = table.Column<int>(type: "int", nullable: true),
                    CartaoId = table.Column<int>(type: "int", nullable: true),
                    DiaVencimento = table.Column<int>(type: "int", nullable: false),
                    DataInicio = table.Column<DateOnly>(type: "date", nullable: false),
                    DataFim = table.Column<DateOnly>(type: "date", nullable: true),
                    TotalParcelas = table.Column<int>(type: "int", nullable: true),
                    Ativa = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SerieSaida", x => x.Id);
                    table.CheckConstraint("CK_SerieSaida_Valor_Positivo", "`Valor` > 0");
                    table.ForeignKey(
                        name: "FK_SerieSaida_Cartao_CartaoId",
                        column: x => x.CartaoId,
                        principalTable: "Cartao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "DepositoCofrinho",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CofrinhoId = table.Column<int>(type: "int", nullable: false),
                    ContaOrigem = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepositoCofrinho", x => x.Id);
                    table.CheckConstraint("CK_DepositoCofrinho_Valor_Positivo", "`Valor` > 0");
                    table.ForeignKey(
                        name: "FK_DepositoCofrinho_Cofrinho_CofrinhoId",
                        column: x => x.CofrinhoId,
                        principalTable: "Cofrinho",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Saida",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    CategoriaId = table.Column<int>(type: "int", nullable: false),
                    Descricao = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FormaPagamento = table.Column<int>(type: "int", nullable: false),
                    Pessoa = table.Column<int>(type: "int", nullable: true),
                    CartaoId = table.Column<int>(type: "int", nullable: true),
                    CofrinhoId = table.Column<int>(type: "int", nullable: true),
                    PessoaCofrinhoCompartilhado = table.Column<int>(type: "int", nullable: true),
                    Vencimento = table.Column<DateOnly>(type: "date", nullable: true),
                    Situacao = table.Column<int>(type: "int", nullable: false),
                    DataPagamento = table.Column<DateOnly>(type: "date", nullable: true),
                    FaturaReferencia = table.Column<DateOnly>(type: "date", nullable: true),
                    FaturaVencimento = table.Column<DateOnly>(type: "date", nullable: true),
                    SerieId = table.Column<int>(type: "int", nullable: true),
                    NumeroParcela = table.Column<int>(type: "int", nullable: true),
                    OrigemImportacao = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Saida", x => x.Id);
                    table.CheckConstraint("CK_Saida_Valor_Positivo", "`Valor` > 0");
                    table.ForeignKey(
                        name: "FK_Saida_Cartao_CartaoId",
                        column: x => x.CartaoId,
                        principalTable: "Cartao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Saida_Cofrinho_CofrinhoId",
                        column: x => x.CofrinhoId,
                        principalTable: "Cofrinho",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Saida_SerieSaida_SerieId",
                        column: x => x.SerieId,
                        principalTable: "SerieSaida",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_DepositoCofrinho_CofrinhoId",
                table: "DepositoCofrinho",
                column: "CofrinhoId");

            migrationBuilder.CreateIndex(
                name: "IX_Entrada_Data",
                table: "Entrada",
                column: "Data");

            migrationBuilder.CreateIndex(
                name: "IX_Entrada_OrigemImportacao",
                table: "Entrada",
                column: "OrigemImportacao",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FaturaPagamento_CartaoId",
                table: "FaturaPagamento",
                column: "CartaoId");

            migrationBuilder.CreateIndex(
                name: "IX_Saida_CartaoId",
                table: "Saida",
                column: "CartaoId");

            migrationBuilder.CreateIndex(
                name: "IX_Saida_CofrinhoId",
                table: "Saida",
                column: "CofrinhoId");

            migrationBuilder.CreateIndex(
                name: "IX_Saida_Data",
                table: "Saida",
                column: "Data");

            migrationBuilder.CreateIndex(
                name: "IX_Saida_OrigemImportacao",
                table: "Saida",
                column: "OrigemImportacao",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Saida_SerieId",
                table: "Saida",
                column: "SerieId");

            migrationBuilder.CreateIndex(
                name: "IX_SerieSaida_CartaoId",
                table: "SerieSaida",
                column: "CartaoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DepositoCofrinho");

            migrationBuilder.DropTable(
                name: "Entrada");

            migrationBuilder.DropTable(
                name: "FaturaPagamento");

            migrationBuilder.DropTable(
                name: "Saida");

            migrationBuilder.DropTable(
                name: "Transferencia");

            migrationBuilder.DropTable(
                name: "Cofrinho");

            migrationBuilder.DropTable(
                name: "SerieSaida");

            migrationBuilder.DropTable(
                name: "Cartao");
        }
    }
}
