using System.Net;
using System.Text.Json;
using ControlSupport.Api.Common.Correo;
using ControlSupport.Api.Common.Endpoints;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia;
using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>
/// La API real contra el PostgreSQL de la fixture. Cada prueba puede cambiar el entorno, la configuración
/// (un valor null quita la clave) y los servicios.
/// </summary>
public sealed class ApiFactory(
    BaseDatosFixture baseDatos,
    string entorno = "Testing",
    IReadOnlyDictionary<string, string?>? configuracion = null,
    Action<IServiceCollection>? servicios = null) : WebApplicationFactory<Program>
{
    public const string OrigenPermitido = "http://localhost:4200";
    public const string RedProxyConfiable = "10.0.0.0/8";
    public const string ClaveFirmaPruebas = "clave-de-firma-de-pruebas-con-mas-de-32-bytes";
    public const string UrlWeb = "http://localhost:4200";

    public ContadorEjecuciones Contador => Services.GetRequiredService<ContadorEjecuciones>();
    public EventosSeguridadEnMemoria EventosSeguridad => Services.GetRequiredService<EventosSeguridadEnMemoria>();
    public CorreosEnMemoria Correos => Services.GetRequiredService<CorreosEnMemoria>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var valores = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = baseDatos.CadenaApp,
            ["Cors:OrigenesPermitidos:0"] = OrigenPermitido,
            ["RateLimiting:General:LimitePeticiones"] = "100000",
            ["RateLimiting:General:VentanaSegundos"] = "60",
            ["Documentacion:HabilitarInterfaz"] = "true",
            ["ProxyConfiable:Redes:0"] = RedProxyConfiable,
            ["Serilog:MinimumLevel:Default"] = "Warning",
            ["Jwt:ClaveFirma"] = ClaveFirmaPruebas,
            ["Web:UrlBase"] = UrlWeb,
            ["RateLimiting:Autenticacion:LimitePeticiones"] = "100000",
        };
        foreach (var (clave, valor) in configuracion ?? new Dictionary<string, string?>())
        {
            valores[clave] = valor;
        }

        builder.UseEnvironment(entorno);
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(valores.Where(par => par.Value is not null)));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<ContadorEjecuciones>();
            services.AddSingleton<EventosSeguridadEnMemoria>();
            services.AddSingleton<CorreosEnMemoria>();
            services.AddSingleton<IEnviadorCorreo>(proveedor => proveedor.GetRequiredService<CorreosEnMemoria>());
            services.AddSingleton<IEventosSeguridad>(proveedor => proveedor.GetRequiredService<EventosSeguridadEnMemoria>());
            services.AddSingleton<IEndpointsAdicionales, EndpointsDePrueba>();
            services.AddScoped<IValidator<PruebaValidacionRequest>, PruebaValidacionValidator>();
            services.AddDbContext<PruebasDbContext>(opciones =>
                ControlSupportDbContextFactory.ConfigurarNpgsql(opciones, baseDatos.CadenaApp));
            servicios?.Invoke(services);
        });
    }

    /// <summary>Envía una petición fijando la IP remota (TestServer no la asigna por sí mismo).</summary>
    public Task<HttpContext> EnviarDesdeAsync(IPAddress ipRemota, string metodo, string ruta, Action<HttpRequest>? configurar = null) =>
        Server.SendAsync(contexto =>
        {
            contexto.Connection.RemoteIpAddress = ipRemota;
            contexto.Request.Method = metodo;
            contexto.Request.Path = ruta;
            configurar?.Invoke(contexto.Request);
        });
}

public static class RespuestasHttp
{
    public static async Task<JsonElement> LeerJsonAsync(this HttpResponseMessage respuesta) =>
        JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;

    public static async Task<string> LeerCodigoAsync(this HttpResponseMessage respuesta)
    {
        respuesta.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        return (await respuesta.LeerJsonAsync()).GetProperty("code").GetString()!;
    }
}
