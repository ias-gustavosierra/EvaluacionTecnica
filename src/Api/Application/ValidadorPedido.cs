using System.Text.RegularExpressions;
using NaturalAndina.Api.Domain;

namespace NaturalAndina.Api.Application;

/// <summary>Validación de forma (422). Las mismas reglas y códigos se replican en el cliente Angular.</summary>
public static partial class ValidadorPedido
{
    [GeneratedRegex(@"^\d{5}$")] private static partial Regex Codigo5();
    [GeneratedRegex(@"^3\d{9}$")] private static partial Regex Celular();

    public static (List<ErrorCampo> Errores, List<(Producto Producto, int Cantidad)> Lineas) Validar(
        RegistrarPedidoCommand cmd, IReadOnlyDictionary<string, Producto> catalogo)
    {
        var errores = new List<ErrorCampo>();
        var validas = new List<(Producto, int)>();
        var lineas = cmd.Lineas ?? [];

        if (lineas.Count is < 1 or > 30)
            errores.Add(new("lineas", "CANTIDAD_LINEAS", "El pedido debe tener entre 1 y 30 líneas."));

        var vistos = new HashSet<string>();
        for (var i = 0; i < lineas.Count; i++)
        {
            var l = lineas[i];
            var ok = true;
            Producto? producto = null;
            if (string.IsNullOrWhiteSpace(l.Codigo) || !Codigo5().IsMatch(l.Codigo))
            {
                errores.Add(new($"lineas[{i}].codigo", "FORMATO", "El código debe tener 5 dígitos.")); ok = false;
            }
            else if (!catalogo.TryGetValue(l.Codigo, out producto))
            {
                errores.Add(new($"lineas[{i}].codigo", "NO_EXISTE_EN_CATALOGO", "El código no existe en el catálogo de la campaña.")); ok = false;
            }
            else if (!vistos.Add(l.Codigo))
            {
                errores.Add(new($"lineas[{i}].codigo", "DUPLICADO", "El código está repetido en el pedido.")); ok = false;
            }

            int cantidad = 0;
            if (l.Cantidad is not { ValueKind: System.Text.Json.JsonValueKind.Number } c || !c.TryGetInt32(out cantidad))
            {
                errores.Add(new($"lineas[{i}].cantidad", "ENTERO_REQUERIDO", "La cantidad debe ser un número entero.")); ok = false;
            }
            else if (cantidad is < 1 or > 24)
            {
                errores.Add(new($"lineas[{i}].cantidad", "FUERA_DE_RANGO", "La cantidad debe estar entre 1 y 24.")); ok = false;
            }
            else if (producto is { Tipo: TipoProducto.AyudaVentas } && cantidad > 2)
            {
                errores.Add(new($"lineas[{i}].cantidad", "MAXIMO_AYUDA_VENTAS", "Las ayudas de ventas admiten máximo 2 unidades.")); ok = false;
            }
            if (ok && producto is not null) validas.Add((producto, cantidad));
        }

        var dir = cmd.DireccionEntrega?.Trim();
        if (string.IsNullOrEmpty(dir))
            errores.Add(new("direccionEntrega", "REQUERIDO", "La dirección de entrega es obligatoria."));
        else if (dir.Length is < 10 or > 120)
            errores.Add(new("direccionEntrega", "LONGITUD", "La dirección debe tener entre 10 y 120 caracteres."));

        if (string.IsNullOrEmpty(cmd.CelularContacto))
            errores.Add(new("celularContacto", "REQUERIDO", "El celular de contacto es obligatorio."));
        else if (!Celular().IsMatch(cmd.CelularContacto))
            errores.Add(new("celularContacto", "FORMATO", "El celular debe tener 10 dígitos y empezar por 3."));

        return (errores, validas);
    }
}
