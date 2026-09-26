using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstoqueVegetal.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSessoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sessoes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sessao = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    tipo_sessao = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    dirigente = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    mestre_assistente = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    auxiliar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    explanacao = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    leitura_documento = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    quantidade_filtrada_ml = table.Column<int>(type: "integer", nullable: false),
                    saldo_ml = table.Column<int>(type: "integer", nullable: false),
                    quantidade_consumida_ml = table.Column<int>(type: "integer", nullable: false),
                    copos = table.Column<int>(type: "integer", nullable: false),
                    registrado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sessoes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sessao_vegetais",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sessao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estoque_id = table.Column<Guid>(type: "uuid", nullable: false),
                    volume_ml = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sessao_vegetais", x => x.id);
                    table.ForeignKey(
                        name: "FK_sessao_vegetais_sessoes_sessao_id",
                        column: x => x.sessao_id,
                        principalTable: "sessoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_sessao_vegetais_sessao_id",
                table: "sessao_vegetais",
                column: "sessao_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sessao_vegetais");

            migrationBuilder.DropTable(
                name: "sessoes");
        }
    }
}
