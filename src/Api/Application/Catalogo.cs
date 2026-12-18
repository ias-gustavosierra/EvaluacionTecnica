using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using NaturalAndina.Api.Domain;
using NaturalAndina.Api.Infrastructure;

namespace NaturalAndina.Api.Application;

public sealed record CatalogoCampana(Campana Campana, IReadOnlyDictionary<string, Producto> Productos);

public interface ICatalogo { Task<CatalogoCampana?> Obtener(string campana, CancellationToken ct); }

/// <summary>Catálogo y fechas son datos de solo lectura: se cargan una vez y se sirven de memoria (0 consultas en el camino caliente).</summary>
public sealed class CatalogoEnMemoria(IServiceScopeFactory scopes) : ICatalogo
{
    private readonly ConcurrentDictionary<string, CatalogoCampana> _cache = new();

    public async Task<CatalogoCampana?> Obtener(string campana, CancellationToken ct)
    {
        if (_cache.TryGetValue(campana, out var hit)) return hit;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var c = await db.Campanas.AsNoTracking().FirstOrDefaultAsync(x => x.Codigo == campana, ct);
        if (c is null) return null;
        var productos = await db.Productos.AsNoTracking().Where(p => p.Campana == campana).ToDictionaryAsync(p => p.Codigo, ct);
        return _cache[campana] = new CatalogoCampana(c, productos);
    }
}
