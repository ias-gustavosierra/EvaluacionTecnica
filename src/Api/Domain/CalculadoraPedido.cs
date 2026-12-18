namespace NaturalAndina.Api.Domain;

public readonly record struct ResultadoCalculo(long ValorCatalogo, long Ganancia, long AyudasVentas, long ValorAPagar);

/// <summary>Servicio de dominio puro: aplica las reglas económicas de 4.3. Aritmética entera (COP).</summary>
public static class CalculadoraPedido
{
    public const long PedidoMinimo = 160_000;

    public static int PorcentajeGanancia(long valorCatalogo) =>
        valorCatalogo >= 1_000_000 ? 35 : valorCatalogo >= 400_000 ? 30 : 25;

    public static ResultadoCalculo Calcular(IEnumerable<(Producto Producto, int Cantidad)> lineas)
    {
        long linea = 0, oferta = 0, ayudas = 0;
        foreach (var (p, cantidad) in lineas)
        {
            var subtotal = p.PrecioCatalogo * cantidad;
            switch (p.Tipo)
            {
                case TipoProducto.Linea: linea += subtotal; break;
                case TipoProducto.Oferta: oferta += subtotal; break;
                default: ayudas += subtotal; break;
            }
        }
        var valorCatalogo = linea + oferta;
        // División entera de long positivos = redondeo hacia abajo al peso.
        var ganancia = linea * PorcentajeGanancia(valorCatalogo) / 100;
        return new(valorCatalogo, ganancia, ayudas, valorCatalogo - ganancia + ayudas);
    }
}
