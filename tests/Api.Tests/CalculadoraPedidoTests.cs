using NaturalAndina.Api.Domain;
using NaturalAndina.Api.Infrastructure;

namespace Api.Tests;

public class CalculadoraPedidoTests
{
    private static readonly Dictionary<string, Producto> Cat = Seed.Productos.ToDictionary(p => p.Codigo);
    private static ResultadoCalculo Calc(params (string cod, int cant)[] l) =>
        CalculadoraPedido.Calcular(l.Select(x => (Cat[x.cod], x.cant)));

    [Fact] // Pedido de prueba 1
    public void Pedido1_ofertas_no_generan_ganancia_y_ayudas_se_suman_al_pagar()
    {
        var r = Calc(("20533", 1), ("31187", 2), ("90001", 1));
        Assert.Equal(209_700, r.ValorCatalogo);
        Assert.Equal(32_475, r.Ganancia); // 25 % de 129.900 (solo línea)
        Assert.Equal(6_500, r.AyudasVentas);
        Assert.Equal(183_725, r.ValorAPagar);
    }

    [Fact] // Pedido de prueba 2: las ayudas no cuentan para el mínimo
    public void Pedido2_valor_catalogo_no_incluye_ayudas()
    {
        var r = Calc(("20417", 3), ("90014", 2));
        Assert.Equal(146_700, r.ValorCatalogo);
        Assert.True(r.ValorCatalogo < CalculadoraPedido.PedidoMinimo);
    }

    [Fact] // Pedido de prueba 3: escala del 35 %
    public void Pedido3_escala_35_por_ciento_sobre_productos_de_linea()
    {
        var r = Calc(("20533", 6), ("40220", 4), ("31102", 2), ("40356", 1));
        Assert.Equal(1_117_300, r.ValorCatalogo);
        Assert.Equal(375_340, r.Ganancia); // 35 % de 1.072.400
        Assert.Equal(741_960, r.ValorAPagar);
    }

    [Fact]
    public void Pedido4_valor_a_pagar()
        => Assert.Equal(194_850, Calc(("20533", 2)).ValorAPagar);

    [Theory]
    [InlineData(159_999, 25)] [InlineData(399_999, 25)] [InlineData(400_000, 30)]
    [InlineData(999_999, 30)] [InlineData(1_000_000, 35)]
    public void Escala_de_ganancia_en_los_bordes(long valor, int pct)
        => Assert.Equal(pct, CalculadoraPedido.PorcentajeGanancia(valor));

    [Fact]
    public void Ganancia_se_redondea_hacia_abajo_al_peso()
    {
        // 32.500 * 25 % = 8.125 exacto; 3 labiales = 97.500 * 25 % = 24.375; 1 base (oferta) no suma ganancia.
        // Caso con fracción: crema 48.900 * 1 * 25 % = 12.225 ; x3 = 36.675 ; x1 con oferta 39.900 -> sin fracción.
        // 31102 x 1 + 40220 x 1 = 89.500 -> 22.375; 20417 x 1 (48.900) -> 12.225; 20417 x 3 = 146.700*25 % = 36.675.
        // Fracción real: 129.900 * 25 % = 32.475 exacto; 57.000*... se fuerza con 33 % no existe, por eso se prueba con 1 peso:
        var p = new Producto("x", "00001", "p", TipoProducto.Linea, 101);
        var r = CalculadoraPedido.Calcular([(p, 1)]);
        Assert.Equal(25, r.Ganancia); // 25,25 -> 25
    }
}
