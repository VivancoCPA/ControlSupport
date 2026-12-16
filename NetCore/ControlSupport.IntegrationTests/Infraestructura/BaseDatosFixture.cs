using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia;
using DotNet.Testcontainers.Builders;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(ControlSupport.IntegrationTests.Infraestructura.BaseDatosFixture))]

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>
/// Un PostgreSQL 17 real para toda la suite. Se inicializa con el mismo script de roles que usa deploy/
/// y se migra con el rol de migraciones; la API de las pruebas se conecta con el rol de la aplicación.
/// </summary>
public sealed class BaseDatosFixture : IAsyncLifetime
{
    private const string ClaveMigraciones = "clave-migraciones-pruebas";
    private const string ClaveApp = "clave-app-pruebas";

    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("controlsupport")
        .WithEnvironment("CONTROLSUPPORT_MIGRACIONES_PASSWORD", ClaveMigraciones)
        .WithEnvironment("CONTROLSUPPORT_APP_PASSWORD", ClaveApp)
        .WithResourceMapping(
            FilePath.Of(Path.Combine(AppContext.BaseDirectory, "db-init", "01-roles.sh")),
            DirectoryPath.Of("/docker-entrypoint-initdb.d/"))
        .Build();

    public string CadenaSuperusuario => _contenedor.GetConnectionString();
    public string CadenaMigraciones => ConUsuario("controlsupport_migraciones", ClaveMigraciones);
    public string CadenaApp => ConUsuario("controlsupport_app", ClaveApp);

    public async ValueTask InitializeAsync()
    {
        await _contenedor.StartAsync();
        await using var contexto = CrearContexto(CadenaMigraciones);
        await contexto.Database.MigrateAsync();
        await PruebasDbContext.CrearTablaDePruebaAsync(contexto);
    }

    public async ValueTask DisposeAsync() => await _contenedor.DisposeAsync();

    /// <summary>
    /// Una base nueva en el mismo servidor, con los permisos del script de roles y migrada: para las pruebas
    /// que necesitan partir de tablas vacías. Devuelve su cadena de conexión con el rol de la aplicación.
    /// </summary>
    public async Task<string> CrearBaseMigradaAsync()
    {
        var nombre = $"controlsupport_{Guid.NewGuid():N}";
        await using (var conexion = new NpgsqlConnection(CadenaSuperusuario))
        {
            await conexion.OpenAsync();
            // El nombre lo genera la prueba (no viene de un usuario): el DDL no admite parámetros.
            await new NpgsqlCommand($"CREATE DATABASE {nombre}", conexion).ExecuteNonQueryAsync();
        }

        var cadenaSuperusuario = new NpgsqlConnectionStringBuilder(CadenaSuperusuario) { Database = nombre }.ConnectionString;
        await using (var conexion = new NpgsqlConnection(cadenaSuperusuario))
        {
            await conexion.OpenAsync();
            await new NpgsqlCommand(
                """
                ALTER SCHEMA public OWNER TO controlsupport_migraciones;
                REVOKE CREATE ON SCHEMA public FROM PUBLIC;
                GRANT USAGE ON SCHEMA public TO controlsupport_app;
                ALTER DEFAULT PRIVILEGES FOR ROLE controlsupport_migraciones IN SCHEMA public
                  GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO controlsupport_app;
                ALTER DEFAULT PRIVILEGES FOR ROLE controlsupport_migraciones IN SCHEMA public
                  GRANT USAGE, SELECT ON SEQUENCES TO controlsupport_app;
                """, conexion).ExecuteNonQueryAsync();
        }

        await using (var contexto = CrearContexto(new NpgsqlConnectionStringBuilder(CadenaMigraciones) { Database = nombre }.ConnectionString))
        {
            await contexto.Database.MigrateAsync();
        }

        return new NpgsqlConnectionStringBuilder(CadenaApp) { Database = nombre }.ConnectionString;
    }

    /// <summary>Contexto en modo sistema (ve todas las empresas): para preparar y revisar datos en las pruebas.</summary>
    public static ControlSupportDbContext CrearContexto(string cadenaConexion)
    {
        var opciones = new DbContextOptionsBuilder<ControlSupportDbContext>();
        ControlSupportDbContextFactory.ConfigurarNpgsql(opciones, cadenaConexion);
        return new ControlSupportDbContext(opciones.Options, ContextoEmpresa.ParaSistema());
    }

    private string ConUsuario(string usuario, string clave) =>
        new NpgsqlConnectionStringBuilder(CadenaSuperusuario) { Username = usuario, Password = clave }.ConnectionString;
}
