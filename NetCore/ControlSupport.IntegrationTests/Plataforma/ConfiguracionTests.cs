using ControlSupport.Api.Common.Configuracion;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.AspNetCore.Builder;

namespace ControlSupport.IntegrationTests.Plataforma;

public class ConfiguracionTests(BaseDatosFixture baseDatos)
{
    [Fact]
    public void Sin_cadena_de_conexion_la_api_no_arranca_y_nombra_la_clave()
    {
        using var api = new ApiFactory(baseDatos, configuracion: new Dictionary<string, string?> { ["ConnectionStrings:Default"] = null });

        var error = Should.Throw<Exception>(() => api.CreateClient());

        error.ToString().ShouldContain("ConnectionStrings:Default");
    }

    [Fact]
    public void Con_cors_vacio_en_produccion_la_api_no_arranca_y_nombra_la_clave()
    {
        using var api = new ApiFactory(baseDatos, entorno: "Production",
            configuracion: new Dictionary<string, string?> { ["Cors:OrigenesPermitidos:0"] = null });

        var error = Should.Throw<Exception>(() => api.CreateClient());

        error.ToString().ShouldContain("Cors:OrigenesPermitidos");
    }

    [Fact]
    public void Una_variable_de_entorno_sobrescribe_los_archivos_y_el_archivo_local_sobrescribe_appsettings()
    {
        var carpeta = Directory.CreateTempSubdirectory("controlsupport-config-");
        File.WriteAllText(Path.Combine(carpeta.FullName, "appsettings.json"),
            """{ "PruebaPrecedencia": { "SoloBase": "base", "BaseYLocal": "base", "LocalYEntorno": "base" } }""");
        File.WriteAllText(Path.Combine(carpeta.FullName, "appsettings.Pruebas.local.json"),
            """{ "PruebaPrecedencia": { "BaseYLocal": "local", "LocalYEntorno": "local" } }""");
        Environment.SetEnvironmentVariable("PruebaPrecedencia__LocalYEntorno", "entorno");
        try
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Pruebas",
                ContentRootPath = carpeta.FullName,
            });

            RegistroConfiguracion.AgregarArchivoLocal(builder.Configuration, builder.Environment);

            builder.Configuration["PruebaPrecedencia:SoloBase"].ShouldBe("base");
            builder.Configuration["PruebaPrecedencia:BaseYLocal"].ShouldBe("local");
            builder.Configuration["PruebaPrecedencia:LocalYEntorno"].ShouldBe("entorno");
        }
        finally
        {
            Environment.SetEnvironmentVariable("PruebaPrecedencia__LocalYEntorno", null);
            carpeta.Delete(recursive: true);
        }
    }
}
