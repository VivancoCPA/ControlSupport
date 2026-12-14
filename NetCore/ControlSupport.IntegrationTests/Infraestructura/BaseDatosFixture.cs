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

    public static ControlSupportDbContext CrearContexto(string cadenaConexion)
    {
        var opciones = new DbContextOptionsBuilder<ControlSupportDbContext>();
        ControlSupportDbContextFactory.ConfigurarNpgsql(opciones, cadenaConexion);
        return new ControlSupportDbContext(opciones.Options);
    }

    private string ConUsuario(string usuario, string clave) =>
        new NpgsqlConnectionStringBuilder(CadenaSuperusuario) { Username = usuario, Password = clave }.ConnectionString;
}
