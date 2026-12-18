using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Asesora",
                columns: table => new
                {
                    Codigo = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Documento = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Celular = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    DireccionEntrega = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CupoAsignado = table.Column<long>(type: "bigint", nullable: false),
                    CupoUtilizado = table.Column<long>(type: "bigint", nullable: false),
                    Estado = table.Column<string>(type: "varchar(12)", unicode: false, maxLength: 12, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Asesora", x => x.Codigo);
                    table.CheckConstraint("CK_Asesora_Cupo", "[CupoUtilizado] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Campana",
                columns: table => new
                {
                    Codigo = table.Column<string>(type: "varchar(7)", unicode: false, maxLength: 7, nullable: false),
                    Apertura = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CierreExclusivo = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Campana", x => x.Codigo);
                });

            migrationBuilder.CreateTable(
                name: "Producto",
                columns: table => new
                {
                    Campana = table.Column<string>(type: "varchar(7)", unicode: false, maxLength: 7, nullable: false),
                    Codigo = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Tipo = table.Column<string>(type: "varchar(12)", unicode: false, maxLength: 12, nullable: false),
                    PrecioCatalogo = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Producto", x => new { x.Campana, x.Codigo });
                });

            migrationBuilder.CreateTable(
                name: "Pedido",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Campana = table.Column<string>(type: "varchar(7)", unicode: false, maxLength: 7, nullable: false),
                    AsesoraCodigo = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Estado = table.Column<string>(type: "varchar(12)", unicode: false, maxLength: 12, nullable: false),
                    ValorCatalogo = table.Column<long>(type: "bigint", nullable: false),
                    Ganancia = table.Column<long>(type: "bigint", nullable: false),
                    AyudasVentas = table.Column<long>(type: "bigint", nullable: false),
                    ValorAPagar = table.Column<long>(type: "bigint", nullable: false),
                    DireccionEntrega = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    CelularContacto = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    FechaRegistro = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ClaveIdempotencia = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pedido", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Pedido_Asesora_AsesoraCodigo",
                        column: x => x.AsesoraCodigo,
                        principalTable: "Asesora",
                        principalColumn: "Codigo",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LineaPedido",
                columns: table => new
                {
                    PedidoId = table.Column<long>(type: "bigint", nullable: false),
                    CodigoProducto = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    Cantidad = table.Column<int>(type: "int", nullable: false),
                    PrecioUnitario = table.Column<long>(type: "bigint", nullable: false),
                    Tipo = table.Column<string>(type: "varchar(12)", unicode: false, maxLength: 12, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LineaPedido", x => new { x.PedidoId, x.CodigoProducto });
                    table.ForeignKey(
                        name: "FK_LineaPedido_Pedido_PedidoId",
                        column: x => x.PedidoId,
                        principalTable: "Pedido",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Asesora",
                columns: new[] { "Codigo", "Celular", "CupoAsignado", "CupoUtilizado", "DireccionEntrega", "Documento", "Estado", "Nombre" },
                values: new object[,]
                {
                    { "A-097412", "3152609147", 1500000L, 300000L, "Cl 10 Sur # 43-08, Envigado", "21.874.390", "Activa", "Carmen Elisa Duque Arango" },
                    { "A-118230", "3004182296", 600000L, 150000L, "Cra 50 # 45-12, Bello", "43.512.877", "Activa", "Luz Marina Restrepo Gil" },
                    { "A-120775", "3117025583", 250000L, 70000L, "Cl 30 # 70-41, Medellín", "1.036.448.120", "Activa", "Yorladis Mosquera Palacios" },
                    { "A-131006", "3205540318", 300000L, 300000L, "Cra 65 # 98-20, Medellín", "1.017.229.564", "Suspendida", "Johana Andrea Cardona Ríos" }
                });

            migrationBuilder.InsertData(
                table: "Campana",
                columns: new[] { "Codigo", "Apertura", "CierreExclusivo" },
                values: new object[] { "2027-03", new DateTimeOffset(new DateTime(2027, 2, 9, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, -5, 0, 0, 0)), new DateTimeOffset(new DateTime(2027, 3, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, -5, 0, 0, 0)) });

            migrationBuilder.InsertData(
                table: "Producto",
                columns: new[] { "Campana", "Codigo", "Nombre", "PrecioCatalogo", "Tipo" },
                values: new object[,]
                {
                    { "2027-03", "20417", "Crema hidratante facial 50 ml", 48900L, "Linea" },
                    { "2027-03", "20533", "Fragancia Brisa Andina 100 ml", 129900L, "Linea" },
                    { "2027-03", "31102", "Labial mate tono 04", 32500L, "Linea" },
                    { "2027-03", "31187", "Base líquida tono medio", 39900L, "Oferta" },
                    { "2027-03", "40220", "Set de toallas de cocina x3", 57000L, "Linea" },
                    { "2027-03", "40356", "Termo de acero 500 ml", 44900L, "Oferta" },
                    { "2027-03", "90001", "Catálogo impreso campaña 2027-03", 6500L, "AyudaVentas" },
                    { "2027-03", "90014", "Muestras de fragancia x10", 12000L, "AyudaVentas" }
                });

            migrationBuilder.CreateIndex(
                name: "UX_Pedido_Asesora_Campana_Vigente",
                table: "Pedido",
                columns: new[] { "AsesoraCodigo", "Campana" },
                unique: true,
                filter: "[Estado] <> 'Anulado'");

            migrationBuilder.CreateIndex(
                name: "UX_Pedido_Asesora_Clave",
                table: "Pedido",
                columns: new[] { "AsesoraCodigo", "ClaveIdempotencia" },
                unique: true,
                filter: "[ClaveIdempotencia] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Campana");

            migrationBuilder.DropTable(
                name: "LineaPedido");

            migrationBuilder.DropTable(
                name: "Producto");

            migrationBuilder.DropTable(
                name: "Pedido");

            migrationBuilder.DropTable(
                name: "Asesora");
        }
    }
}
