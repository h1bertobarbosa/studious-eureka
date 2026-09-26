using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstoqueVegetal.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEstoqueLiquido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "estoques_liquidos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_recipiente = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    quantidade_recipientes = table.Column<int>(type: "integer", nullable: false),
                    volume_ml = table.Column<int>(type: "integer", nullable: false),
                    mestre_preparo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    local_preparo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    observacoes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    registrado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_estoques_liquidos", x => x.id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "estoques_liquidos");
        }
    }
}
