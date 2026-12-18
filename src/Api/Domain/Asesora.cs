namespace NaturalAndina.Api.Domain;

public enum EstadoAsesora { Activa = 0, Suspendida = 1 }

public sealed class Asesora
{
    public string Codigo { get; private set; } = default!;
    public string Nombre { get; private set; } = default!;
    public string Documento { get; private set; } = default!;
    public string Celular { get; private set; } = default!;
    public string DireccionEntrega { get; private set; } = default!;
    public long CupoAsignado { get; private set; }
    /// <summary>Suma del valor a pagar de pedidos pendientes (anteriores + actual). Se mantiene de forma atómica.</summary>
    public long CupoUtilizado { get; private set; }
    public EstadoAsesora Estado { get; private set; }

    private Asesora() { }
    public Asesora(string codigo, string nombre, string documento, string celular, string direccion,
                   long cupoAsignado, long pendienteAnterior, EstadoAsesora estado)
        => (Codigo, Nombre, Documento, Celular, DireccionEntrega, CupoAsignado, CupoUtilizado, Estado)
         = (codigo, nombre, documento, celular, direccion, cupoAsignado, pendienteAnterior, estado);

    public long CupoDisponible => CupoAsignado - CupoUtilizado;
    public bool PuedeRegistrarPedidos => Estado == EstadoAsesora.Activa;
    public bool TieneCupoPara(long valorAPagar) => valorAPagar <= CupoDisponible;
}
