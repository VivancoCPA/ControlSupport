using System.Net;
using ControlSupport.IntegrationTests.Infraestructura;

namespace ControlSupport.IntegrationTests.Plataforma;

public class SaludTests(BaseDatosFixture baseDatos)
{
    [Fact]
    public async Task Con_la_base_disponible_responde_200_healthy()
    {
        using var api = new ApiFactory(baseDatos);

        var respuesta = await api.CreateClient().GetAsync("/api/v1/health", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cuerpo = await respuesta.LeerJsonAsync();
        cuerpo.GetProperty("estado").GetString().ShouldBe("Healthy");
        cuerpo.GetProperty("dependencias").GetProperty("baseDatos").GetString().ShouldBe("Healthy");
    }

    [Fact]
    public async Task Con_la_base_no_disponible_responde_503_sin_la_cadena_de_conexion()
    {
        // Un puerto sin servidor equivale, para la API, a un contenedor detenido.
        const string cadenaInaccesible = "Host=127.0.0.1;Port=1;Database=controlsupport;Username=controlsupport_app;Password=clave-que-no-debe-salir;Timeout=2";
        using var api = new ApiFactory(baseDatos, configuracion: new Dictionary<string, string?> { ["ConnectionStrings:Default"] = cadenaInaccesible });

        var respuesta = await api.CreateClient().GetAsync("/api/v1/health", TestContext.Current.CancellationToken);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        var texto = await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var cuerpo = await respuesta.LeerJsonAsync();
        cuerpo.GetProperty("estado").GetString().ShouldBe("Unhealthy");
        cuerpo.GetProperty("dependencias").GetProperty("baseDatos").GetString().ShouldBe("Unhealthy");
        texto.ShouldNotContain("clave-que-no-debe-salir");
        texto.ShouldNotContain("127.0.0.1");
    }
}
