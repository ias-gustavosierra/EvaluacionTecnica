using Microsoft.EntityFrameworkCore;
using NaturalAndina.Api.Domain;
using NaturalAndina.Api.Infrastructure;

namespace NaturalAndina.Api.Application;

public sealed record ObtenerAsesoraQuery(string Codigo, string CampanaActual);

/// <summary>Ley 1581: solo lo necesario para la finalidad (confirmar entrega y cupo). El documento va enmascarado.</summary>
public sealed record AsesoraDto(string Codigo, string Nombre, string Documento, string Celular, string DireccionEntrega,
    string Estado, long CupoDisponible, string? PedidoCampanaActual);

public sealed class ObtenerAsesoraHandler(AppDbContext db) : IQueryHandler<ObtenerAsesoraQuery, AsesoraDto?>
{
    public async Task<AsesoraDto?> Handle(ObtenerAsesoraQuery q, CancellationToken ct)
    {
        var fila = await db.Asesoras.AsNoTracking().Where(a => a.Codigo == q.Codigo)
            .Select(a => new
            {
                a.Codigo, a.Nombre, a.Documento, a.Celular, a.DireccionEntrega, a.Estado,
                Cupo = a.CupoAsignado - a.CupoUtilizado,
                PedidoId = db.Pedidos.Where(p => p.AsesoraCodigo == a.Codigo && p.Campana == q.CampanaActual && p.Estado != EstadoPedido.Anulado)
                    .Select(p => (long?)p.Id).FirstOrDefault(),
            }).FirstOrDefaultAsync(ct);
        return fila is null ? null : new AsesoraDto(fila.Codigo, fila.Nombre, Enmascarar(fila.Documento), fila.Celular,
            fila.DireccionEntrega, fila.Estado.ToString(), fila.Cupo,
            fila.PedidoId is { } id ? Pedido.FormatoId(id) : null);
    }

    /// <summary>"1.036.448.120" -> "***.***.***.120": solo los 3 últimos dígitos.</summary>
    public static string Enmascarar(string documento)
    {
        var visibles = 0;
        var arr = documento.Reverse().Select(c => char.IsDigit(c) && visibles++ >= 3 ? '*' : c).Reverse().ToArray();
        return new string(arr);
    }
}
