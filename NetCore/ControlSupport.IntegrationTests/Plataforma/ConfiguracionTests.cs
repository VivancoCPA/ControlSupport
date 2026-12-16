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

    [Theory]
    [InlineData(null)]
    [InlineData("clave-corta-de-31-bytes-exactos")]
    public void Sin_clave_de_firma_jwt_suficiente_la_api_no_arranca_y_nombra_la_clave(string? clave)
    {
        using var api = new ApiFactory(baseDatos, configuracion: new Dictionary<string, string?> { ["Jwt:ClaveFirma"] = clave });

        var error = Should.Throw<Exception>(() => api.CreateClient());

        error.ToString().ShouldContain("Jwt:ClaveFirma");
    }

    [Fact]
    public void Con_la_semilla_habilitada_sin_contrasena_la_api_no_arranca_y_nombra_la_clave()
    {
        using var api = new ApiFactory(baseDatos, configuracion: SemillaValida(contrasena: null));

        var error = Should.Throw<Exception>(() => api.CreateClient());

        error.ToString().ShouldContain("Semilla:Admin:Contrasena");
    }

    [Fact]
    public void Con_la_semilla_habilitada_y_una_contrasena_fuera_de_la_politica_la_api_no_arranca()
    {
        using var api = new ApiFactory(baseDatos, configuracion: SemillaValida(contrasena: "corta1A"));

        var error = Should.Throw<Exception>(() => api.CreateClient());

        error.ToString().ShouldContain("Semilla:Admin:Contrasena");
    }

    [Fact]
    public async Task Con_la_semilla_deshabilitada_arranca_sin_sus_valores()
    {
        using var api = new ApiFactory(baseDatos, configuracion: new Dictionary<string, string?> { ["Semilla:Habilitada"] = "false" });

        var respuesta = await api.CreateClient().GetAsync(new Uri("/api/v1/health", UriKind.Relative), TestContext.Current.CancellationToken);

        respuesta.IsSuccessStatusCode.ShouldBeTrue();
    }

    private static Dictionary<string, string?> SemillaValida(string? contrasena) => new()
    {
        ["Semilla:Habilitada"] = "true",
        ["Semilla:Empresa:Ruc"] = "20123456789",
        ["Semilla:Empresa:RazonSocial"] = "Empresa Demo S.A.C.",
        ["Semilla:Empresa:NombreCorto"] = "Demo",
        ["Semilla:Sede:Codigo"] = "PRINCIPAL",
        ["Semilla:Sede:Nombre"] = "Sede principal",
        ["Semilla:Sede:TipoSede"] = "PLANTA",
        ["Semilla:Admin:Email"] = "admin@demo.pe",
        ["Semilla:Admin:NombreCompleto"] = "Administrador",
        ["Semilla:Admin:Contrasena"] = contrasena,
    };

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
