using NaturalAndina.Api.Domain;

namespace NaturalAndina.Api.Infrastructure;

/// <summary>Datos semilla de 4.1 (sintéticos). Se cargan por migración (HasData).</summary>
public static class Seed
{
    public const string CampanaActual = "2027-03";
    private static readonly TimeSpan Bogota = TimeSpan.FromHours(-5);

    public static readonly Campana[] Campanas =
    [
        new(CampanaActual, new DateTimeOffset(2027, 2, 9, 0, 0, 0, Bogota), new DateTimeOffset(2027, 3, 2, 0, 0, 0, Bogota)),
    ];

    public static readonly Producto[] Productos =
    [
        new(CampanaActual, "20417", "Crema hidratante facial 50 ml", TipoProducto.Linea, 48_900),
        new(CampanaActual, "20533", "Fragancia Brisa Andina 100 ml", TipoProducto.Linea, 129_900),
        new(CampanaActual, "31102", "Labial mate tono 04", TipoProducto.Linea, 32_500),
        new(CampanaActual, "31187", "Base líquida tono medio", TipoProducto.Oferta, 39_900),
        new(CampanaActual, "40220", "Set de toallas de cocina x3", TipoProducto.Linea, 57_000),
        new(CampanaActual, "40356", "Termo de acero 500 ml", TipoProducto.Oferta, 44_900),
        new(CampanaActual, "90001", "Catálogo impreso campaña 2027-03", TipoProducto.AyudaVentas, 6_500),
        new(CampanaActual, "90014", "Muestras de fragancia x10", TipoProducto.AyudaVentas, 12_000),
    ];

    public static readonly Asesora[] Asesoras =
    [
        new("A-118230", "Luz Marina Restrepo Gil", "43.512.877", "3004182296", "Cra 50 # 45-12, Bello", 600_000, 150_000, EstadoAsesora.Activa),
        new("A-120775", "Yorladis Mosquera Palacios", "1.036.448.120", "3117025583", "Cl 30 # 70-41, Medellín", 250_000, 70_000, EstadoAsesora.Activa),
        new("A-097412", "Carmen Elisa Duque Arango", "21.874.390", "3152609147", "Cl 10 Sur # 43-08, Envigado", 1_500_000, 300_000, EstadoAsesora.Activa),
        new("A-131006", "Johana Andrea Cardona Ríos", "1.017.229.564", "3205540318", "Cra 65 # 98-20, Medellín", 300_000, 300_000, EstadoAsesora.Suspendida),
    ];
}
