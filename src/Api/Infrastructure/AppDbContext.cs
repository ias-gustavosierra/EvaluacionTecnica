using Microsoft.EntityFrameworkCore;
using NaturalAndina.Api.Domain;

namespace NaturalAndina.Api.Infrastructure;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Asesora> Asesoras => Set<Asesora>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<Campana> Campanas => Set<Campana>();
    public DbSet<Producto> Productos => Set<Producto>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Asesora>(e =>
        {
            e.ToTable("Asesora");
            e.HasKey(a => a.Codigo);
            e.Property(a => a.Codigo).HasMaxLength(10).IsUnicode(false);
            e.Property(a => a.Nombre).HasMaxLength(120);
            e.Property(a => a.Documento).HasMaxLength(20).IsUnicode(false);
            e.Property(a => a.Celular).HasMaxLength(20).IsUnicode(false);
            e.Property(a => a.DireccionEntrega).HasMaxLength(120);
            e.Property(a => a.Estado).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            e.Ignore(a => a.CupoDisponible);
            e.Ignore(a => a.PuedeRegistrarPedidos);
            e.ToTable(t => t.HasCheckConstraint("CK_Asesora_Cupo", "[CupoUtilizado] >= 0"));
            e.HasData(Seed.Asesoras);
        });

        mb.Entity<Campana>(e =>
        {
            e.ToTable("Campana");
            e.HasKey(c => c.Codigo);
            e.Property(c => c.Codigo).HasMaxLength(7).IsUnicode(false);
            e.HasData(Seed.Campanas);
        });

        mb.Entity<Producto>(e =>
        {
            e.ToTable("Producto");
            e.HasKey(p => new { p.Campana, p.Codigo });
            e.Property(p => p.Campana).HasMaxLength(7).IsUnicode(false);
            e.Property(p => p.Codigo).HasMaxLength(5).IsUnicode(false);
            e.Property(p => p.Nombre).HasMaxLength(120);
            e.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            e.HasData(Seed.Productos);
        });

        mb.Entity<Pedido>(e =>
        {
            e.ToTable("Pedido");
            e.HasKey(p => p.Id); // identity bigint, clustered: inserción al final, sin page splits en el cierre
            e.Property(p => p.Campana).HasMaxLength(7).IsUnicode(false);
            e.Property(p => p.AsesoraCodigo).HasMaxLength(10).IsUnicode(false);
            e.Property(p => p.Estado).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            e.Property(p => p.DireccionEntrega).HasMaxLength(120);
            e.Property(p => p.CelularContacto).HasMaxLength(10).IsUnicode(false);
            e.Property(p => p.ClaveIdempotencia).HasMaxLength(64).IsUnicode(false);
            e.HasOne<Asesora>().WithMany().HasForeignKey(p => p.AsesoraCodigo);
            // Un pedido vigente por asesora y campaña: la BD es la autoridad final contra carreras y reintentos.
            // Columna calculada: 0 si el pedido está vigente, su Id si está anulado (los anulados no chocan entre sí).
            // Se evita el índice filtrado: EF parametriza "Estado <> @p" y el optimizador no usa un índice filtrado con
            // parámetros -> scan de 5,4 M filas (113.453 lecturas vs 3). Este índice sirve para buscar Y para hacer cumplir la unicidad.
            e.Property<long>("SlotVigente").HasComputedColumnSql("CASE WHEN [Estado] = 'Anulado' THEN [Id] ELSE CAST(0 AS bigint) END", stored: true);
            e.HasIndex("AsesoraCodigo", "Campana", "SlotVigente").IsUnique().HasDatabaseName("UX_Pedido_Asesora_Campana_Vigente");
            e.HasIndex(p => new { p.AsesoraCodigo, p.ClaveIdempotencia }).IsUnique()
                .HasDatabaseName("UX_Pedido_Asesora_Clave").HasFilter("[ClaveIdempotencia] IS NOT NULL");
            e.Navigation(p => p.Lineas).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.HasMany(p => p.Lineas).WithOne().HasForeignKey(l => l.PedidoId);
        });

        mb.Entity<LineaPedido>(e =>
        {
            e.ToTable("LineaPedido");
            e.HasKey(l => new { l.PedidoId, l.CodigoProducto });
            e.Property(l => l.CodigoProducto).HasMaxLength(5).IsUnicode(false);
            e.Property(l => l.Tipo).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
        });
    }
}
