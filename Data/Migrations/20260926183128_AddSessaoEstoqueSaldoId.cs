using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstoqueVegetal.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSessaoEstoqueSaldoId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "estoque_saldo_id",
                table: "sessoes",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "estoque_saldo_id",
                table: "sessoes");
        }
    }
}
