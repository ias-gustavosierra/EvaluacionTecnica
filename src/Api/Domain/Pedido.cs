namespace NaturalAndina.Api.Domain;

public enum EstadoPedido { PendientePago = 0, Anulado = 1 }

public sealed class LineaPedido
{
    public long PedidoId { get; private set; }
    public string CodigoProducto { get; private set; } = default!;
    public int Cantidad { get; private set; }
    public long PrecioUnitario { get; private set; } // precio congelado al registrar
    public TipoProducto Tipo { get; private set; }

    private LineaPedido() { }
    internal LineaPedido(Producto p, int cantidad)
        => (CodigoProducto, Cantidad, PrecioUnitario, Tipo) = (p.Codigo, cantidad, p.PrecioCatalogo, p.Tipo);
}

/// <summary>Agregado raíz. Las líneas solo se modifican a través de él.</summary>
public sealed class Pedido
{
    private readonly List<LineaPedido> _lineas = new();

    public long Id { get; private set; }
    public string Campana { get; private set; } = default!;
    public string AsesoraCodigo { get; private set; } = default!;
    public EstadoPedido Estado { get; private set; }
    public long ValorCatalogo { get; private set; }
    public long Ganancia { get; private set; }
    public long AyudasVentas { get; private set; }
    public long ValorAPagar { get; private set; }
    public string DireccionEntrega { get; private set; } = default!;
    public string CelularContacto { get; private set; } = default!;
    public DateTimeOffset FechaRegistro { get; private set; }
    public string? ClaveIdempotencia { get; private set; }
    public IReadOnlyCollection<LineaPedido> Lineas => _lineas;

    private Pedido() { }

    public static Pedido Registrar(string campana, string asesoraCodigo,
        IReadOnlyList<(Producto Producto, int Cantidad)> lineas, string direccion, string celular,
        DateTimeOffset ahora, string? claveIdempotencia)
    {
        if (lineas.Count is < 1 or > 30) throw new ArgumentException("Un pedido tiene de 1 a 30 líneas.");
        var calculo = CalculadoraPedido.Calcular(lineas);
        if (calculo.ValorCatalogo < CalculadoraPedido.PedidoMinimo)
            throw new InvalidOperationException("El pedido no alcanza el mínimo.");
        var p = new Pedido
        {
            Campana = campana, AsesoraCodigo = asesoraCodigo, Estado = EstadoPedido.PendientePago,
            ValorCatalogo = calculo.ValorCatalogo, Ganancia = calculo.Ganancia, AyudasVentas = calculo.AyudasVentas,
            ValorAPagar = calculo.ValorAPagar, DireccionEntrega = direccion, CelularContacto = celular,
            FechaRegistro = ahora, ClaveIdempotencia = claveIdempotencia,
        };
        p._lineas.AddRange(lineas.Select(l => new LineaPedido(l.Producto, l.Cantidad)));
        return p;
    }

    public static string FormatoId(long id) => $"P-{id}";
}
