namespace NaturalAndina.Api.Domain;

public enum TipoProducto { Linea = 0, Oferta = 1, AyudaVentas = 2 }

/// <summary>Producto del catálogo de una campaña (dato semilla, solo lectura).</summary>
public sealed class Producto
{
    public string Campana { get; private set; } = default!;
    public string Codigo { get; private set; } = default!;
    public string Nombre { get; private set; } = default!;
    public TipoProducto Tipo { get; private set; }
    public long PrecioCatalogo { get; private set; }

    private Producto() { }
    public Producto(string campana, string codigo, string nombre, TipoProducto tipo, long precio)
        => (Campana, Codigo, Nombre, Tipo, PrecioCatalogo) = (campana, codigo, nombre, tipo, precio);
}

public sealed class Campana
{
    public string Codigo { get; private set; } = default!;
    public DateTimeOffset Apertura { get; private set; }
    /// <summary>Primer instante en que ya no se reciben pedidos (exclusivo).</summary>
    public DateTimeOffset CierreExclusivo { get; private set; }

    private Campana() { }
    public Campana(string codigo, DateTimeOffset apertura, DateTimeOffset cierreExclusivo)
        => (Codigo, Apertura, CierreExclusivo) = (codigo, apertura, cierreExclusivo);

    public bool AceptaPedidos(DateTimeOffset ahora) => ahora >= Apertura && ahora < CierreExclusivo;
}
