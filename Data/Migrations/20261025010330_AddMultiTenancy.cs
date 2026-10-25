using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EstoqueVegetal.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddMultiTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_sessao_vegetais_sessoes_sessao_id",
                table: "sessao_vegetais");

            migrationBuilder.DropIndex(
                name: "IX_sessao_vegetais_sessao_id",
                table: "sessao_vegetais");

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "users",
                type: "uuid",
                nullable: false);

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "sessoes",
                type: "uuid",
                nullable: false);

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "sessao_vegetais",
                type: "uuid",
                nullable: false);

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "estoques_liquidos",
                type: "uuid",
                nullable: false);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_sessoes_tenant_id_id",
                table: "sessoes",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_estoques_liquidos_tenant_id_id",
                table: "estoques_liquidos",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "tenants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tenants", x => x.id);
                });

            migrationBuilder.InsertData(
                table: "tenants",
                columns: new[] { "id", "is_active", "name" },
                values: new object[] { new Guid("11111111-1111-4111-8111-111111111111"), true, "Organização inicial" });

            migrationBuilder.CreateIndex(
                name: "IX_users_tenant_id",
                table: "users",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_sessoes_tenant_id_estoque_saldo_id",
                table: "sessoes",
                columns: new[] { "tenant_id", "estoque_saldo_id" });

            migrationBuilder.CreateIndex(
                name: "IX_sessao_vegetais_tenant_id_estoque_id",
                table: "sessao_vegetais",
                columns: new[] { "tenant_id", "estoque_id" });

            migrationBuilder.CreateIndex(
                name: "IX_sessao_vegetais_tenant_id_sessao_id",
                table: "sessao_vegetais",
                columns: new[] { "tenant_id", "sessao_id" });

            migrationBuilder.AddForeignKey(
                name: "FK_estoques_liquidos_tenants_tenant_id",
                table: "estoques_liquidos",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sessao_vegetais_estoques_liquidos_tenant_id_estoque_id",
                table: "sessao_vegetais",
                columns: new[] { "tenant_id", "estoque_id" },
                principalTable: "estoques_liquidos",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sessao_vegetais_sessoes_tenant_id_sessao_id",
                table: "sessao_vegetais",
                columns: new[] { "tenant_id", "sessao_id" },
                principalTable: "sessoes",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_sessao_vegetais_tenants_tenant_id",
                table: "sessao_vegetais",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sessoes_estoques_liquidos_tenant_id_estoque_saldo_id",
                table: "sessoes",
                columns: new[] { "tenant_id", "estoque_saldo_id" },
                principalTable: "estoques_liquidos",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sessoes_tenants_tenant_id",
                table: "sessoes",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_users_tenants_tenant_id",
                table: "users",
                column: "tenant_id",
                principalTable: "tenants",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_estoques_liquidos_tenants_tenant_id",
                table: "estoques_liquidos");

            migrationBuilder.DropForeignKey(
                name: "FK_sessao_vegetais_estoques_liquidos_tenant_id_estoque_id",
                table: "sessao_vegetais");

            migrationBuilder.DropForeignKey(
                name: "FK_sessao_vegetais_sessoes_tenant_id_sessao_id",
                table: "sessao_vegetais");

            migrationBuilder.DropForeignKey(
                name: "FK_sessao_vegetais_tenants_tenant_id",
                table: "sessao_vegetais");

            migrationBuilder.DropForeignKey(
                name: "FK_sessoes_estoques_liquidos_tenant_id_estoque_saldo_id",
                table: "sessoes");

            migrationBuilder.DropForeignKey(
                name: "FK_sessoes_tenants_tenant_id",
                table: "sessoes");

            migrationBuilder.DropForeignKey(
                name: "FK_users_tenants_tenant_id",
                table: "users");

            migrationBuilder.DropTable(
                name: "tenants");

            migrationBuilder.DropIndex(
                name: "IX_users_tenant_id",
                table: "users");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_sessoes_tenant_id_id",
                table: "sessoes");

            migrationBuilder.DropIndex(
                name: "IX_sessoes_tenant_id_estoque_saldo_id",
                table: "sessoes");

            migrationBuilder.DropIndex(
                name: "IX_sessao_vegetais_tenant_id_estoque_id",
                table: "sessao_vegetais");

            migrationBuilder.DropIndex(
                name: "IX_sessao_vegetais_tenant_id_sessao_id",
                table: "sessao_vegetais");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_estoques_liquidos_tenant_id_id",
                table: "estoques_liquidos");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "users");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "sessoes");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "sessao_vegetais");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "estoques_liquidos");

            migrationBuilder.CreateIndex(
                name: "IX_sessao_vegetais_sessao_id",
                table: "sessao_vegetais",
                column: "sessao_id");

            migrationBuilder.AddForeignKey(
                name: "FK_sessao_vegetais_sessoes_sessao_id",
                table: "sessao_vegetais",
                column: "sessao_id",
                principalTable: "sessoes",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
