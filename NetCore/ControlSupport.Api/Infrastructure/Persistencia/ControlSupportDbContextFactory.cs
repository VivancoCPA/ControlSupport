using ControlSupport.Api.Common.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ControlSupport.Api.Infrastructure.Persistencia;

/// <summary>
/// Solo para las herramientas de EF (`dotnet ef migrations add`). La cadena se toma de la variable de
/// entorno ConnectionStrings__Default; generar una migración no necesita conectarse, y `database update`
/// recibe la cadena del rol de migraciones con `--connection`.
/// </summary>
internal sealed class ControlSupportDbContextFactory : IDesignTimeDbContextFactory<ControlSupportDbContext>
{
    public ControlSupportDbContext CreateDbContext(string[] args)
    {
        var cadenaConexion = Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? "Host=localhost";
        var opciones = new DbContextOptionsBuilder<ControlSupportDbContext>();
        ConfigurarNpgsql(opciones, cadenaConexion);
        return new ControlSupportDbContext(opciones.Options, ContextoEmpresa.ParaSistema());
    }

    internal static void ConfigurarNpgsql(DbContextOptionsBuilder opciones, string cadenaConexion) =>
        opciones.UseNpgsql(cadenaConexion).UseSnakeCaseNamingConvention();
}
