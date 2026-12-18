using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class IndiceVigenteSinFiltro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Pedido_Asesora_Campana_Vigente",
                table: "Pedido");

            migrationBuilder.AddColumn<long>(
                name: "SlotVigente",
                table: "Pedido",
                type: "bigint",
                nullable: false,
                computedColumnSql: "CASE WHEN [Estado] = 'Anulado' THEN [Id] ELSE CAST(0 AS bigint) END",
                stored: true);

            migrationBuilder.CreateIndex(
                name: "UX_Pedido_Asesora_Campana_Vigente",
                table: "Pedido",
                columns: new[] { "AsesoraCodigo", "Campana", "SlotVigente" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Pedido_Asesora_Campana_Vigente",
                table: "Pedido");

            migrationBuilder.DropColumn(
                name: "SlotVigente",
                table: "Pedido");

            migrationBuilder.CreateIndex(
                name: "UX_Pedido_Asesora_Campana_Vigente",
                table: "Pedido",
                columns: new[] { "AsesoraCodigo", "Campana" },
                unique: true,
                filter: "[Estado] <> 'Anulado'");
        }
    }
}
