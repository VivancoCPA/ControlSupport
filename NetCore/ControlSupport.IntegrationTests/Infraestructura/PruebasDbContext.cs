using ControlSupport.Api.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>Tabla que existe solo en la base de pruebas, para probar el contrato de paginación con filas reales.</summary>
public sealed class PruebasDbContext(DbContextOptions<PruebasDbContext> options) : DbContext(options)
{
    public const int CantidadElementos = 45;

    public DbSet<PruebaElemento> Elementos => Set<PruebaElemento>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<PruebaElemento>().ToTable("prueba_elemento");

    /// <summary>La crea el rol de migraciones; los privilegios por defecto dan SELECT al rol de la aplicación.</summary>
    public static async Task CrearTablaDePruebaAsync(ControlSupportDbContext contextoMigraciones)
    {
        await contextoMigraciones.Database.ExecuteSqlAsync($"CREATE TABLE prueba_elemento (id integer PRIMARY KEY, nombre text NOT NULL)");
        await contextoMigraciones.Database.ExecuteSqlAsync($"""
            INSERT INTO prueba_elemento (id, nombre)
            SELECT n, 'elemento-' || lpad(n::text, 2, '0') FROM generate_series(1, {CantidadElementos}) AS n
            """);
    }
}

public sealed class PruebaElemento
{
    public int Id { get; set; }
    public required string Nombre { get; set; }
}
