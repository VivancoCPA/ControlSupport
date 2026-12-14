using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ControlSupport.IntegrationTests.Plataforma;

public sealed class IdempotenciaTests : IDisposable
{
    private const string Ruta = "/api/v1/pruebas/operaciones";

    private readonly BaseDatosFixture _baseDatos;
    private readonly RelojControlable _reloj = new();
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;

    public IdempotenciaTests(BaseDatosFixture baseDatos)
    {
        _baseDatos = baseDatos;
        _api = new ApiFactory(baseDatos, servicios: services => services.AddSingleton<IClock>(_reloj));
        _cliente = _api.CreateClient();
    }

    public void Dispose() => _api.Dispose();

    private Task<HttpResponseMessage> EnviarAsync(string? clave, string valor, string query = "")
    {
        var peticion = new HttpRequestMessage(HttpMethod.Post, Ruta + query) { Content = JsonContent.Create(new { valor }) };
        if (clave is not null)
        {
            peticion.Headers.TryAddWithoutValidation("Idempotency-Key", clave);
        }

        return _cliente.SendAsync(peticion, TestContext.Current.CancellationToken);
    }

    private async Task<int> RegistrosConClaveAsync(string clave)
    {
        await using var contexto = BaseDatosFixture.CrearContexto(_baseDatos.CadenaApp);
        return await contexto.RegistrosIdempotencia.CountAsync(registro => registro.Clave == clave, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Reenviar_la_misma_operacion_devuelve_la_misma_respuesta_sin_ejecutar_de_nuevo()
    {
        var clave = Guid.NewGuid().ToString();

        var primera = await EnviarAsync(clave, "a");
        var segunda = await EnviarAsync(clave, "a");

        primera.StatusCode.ShouldBe(HttpStatusCode.Created);
        segunda.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await segunda.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .ShouldBe(await primera.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        segunda.Headers.GetValues("Idempotent-Replayed").ShouldBe(["true"]);
        primera.Headers.Contains("Idempotent-Replayed").ShouldBeFalse();
        _api.Contador.Total.ShouldBe(1);
    }

    [Fact]
    public async Task La_misma_clave_con_otro_cuerpo_devuelve_422_sin_ejecutar()
    {
        var clave = Guid.NewGuid().ToString();
        await EnviarAsync(clave, "a");

        var respuesta = await EnviarAsync(clave, "b");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await respuesta.LeerCodigoAsync()).ShouldBe("CLAVE_IDEMPOTENCIA_REUTILIZADA");
        _api.Contador.Total.ShouldBe(1);
    }

    [Fact]
    public async Task Dos_peticiones_concurrentes_con_la_misma_clave_se_ejecutan_una_sola_vez()
    {
        var clave = Guid.NewGuid().ToString();

        var respuestas = await Task.WhenAll(EnviarAsync(clave, "a", "?demoraMs=500"), EnviarAsync(clave, "a", "?demoraMs=500"));

        _api.Contador.Total.ShouldBe(1);
        respuestas.Count(respuesta => respuesta.StatusCode == HttpStatusCode.Created).ShouldBeGreaterThanOrEqualTo(1);
        foreach (var otra in respuestas.Where(respuesta => respuesta.StatusCode != HttpStatusCode.Created))
        {
            otra.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await otra.LeerCodigoAsync()).ShouldBe("OPERACION_EN_PROCESO");
        }
    }

    [Fact]
    public async Task Una_operacion_fallida_libera_la_clave_y_el_reintento_se_ejecuta()
    {
        var clave = Guid.NewGuid().ToString();

        var fallida = await EnviarAsync(clave, "a", "?fallar=true");
        var reintento = await EnviarAsync(clave, "a");

        fallida.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        reintento.StatusCode.ShouldBe(HttpStatusCode.Created);
        reintento.Headers.Contains("Idempotent-Replayed").ShouldBeFalse();
        _api.Contador.Total.ShouldBe(2);
    }

    [Fact]
    public async Task Una_clave_con_espacios_devuelve_400()
    {
        var respuesta = await EnviarAsync("clave con espacios", "a");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty("Idempotency-Key", out _).ShouldBeTrue();
        _api.Contador.Total.ShouldBe(0);
    }

    [Fact]
    public async Task Una_clave_vacia_devuelve_400()
    {
        // HttpClient descarta los headers vacíos: se arma la petición directamente en el servidor de pruebas.
        var contexto = await _api.EnviarDesdeAsync(IPAddress.Loopback, HttpMethods.Post, Ruta, request =>
        {
            request.Headers["Idempotency-Key"] = "";
            request.ContentType = "application/json";
            request.Body = new MemoryStream(Encoding.UTF8.GetBytes("""{"valor":"a"}"""));
        });

        contexto.Response.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        _api.Contador.Total.ShouldBe(0);
    }

    [Fact]
    public async Task Una_clave_de_101_caracteres_devuelve_400()
    {
        var respuesta = await EnviarAsync(new string('k', 101), "a");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
    }

    [Fact]
    public async Task Sin_clave_se_ejecuta_siempre_y_no_se_guarda_nada()
    {
        var valorUnico = Guid.NewGuid().ToString();
        var hashCuerpo = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($$"""{"valor":"{{valorUnico}}"}""")));

        await EnviarAsync(null, valorUnico);
        await EnviarAsync(null, valorUnico);

        _api.Contador.Total.ShouldBe(2);
        await using var contexto = BaseDatosFixture.CrearContexto(_baseDatos.CadenaApp);
        (await contexto.RegistrosIdempotencia.CountAsync(registro => registro.HashPeticion == hashCuerpo, TestContext.Current.CancellationToken))
            .ShouldBe(0);
    }

    [Fact]
    public async Task El_hash_guardado_corresponde_al_cuerpo_enviado()
    {
        var clave = Guid.NewGuid().ToString();
        var hashCuerpo = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("""{"valor":"a"}""")));

        await EnviarAsync(clave, "a");

        await using var contexto = BaseDatosFixture.CrearContexto(_baseDatos.CadenaApp);
        var registro = await contexto.RegistrosIdempotencia.SingleAsync(registro => registro.Clave == clave, TestContext.Current.CancellationToken);
        registro.HashPeticion.ShouldBe(hashCuerpo);
        registro.Estado.ShouldBe("COMPLETADA");
        registro.CodigoEstado.ShouldBe(201);
    }

    [Fact]
    public async Task Una_clave_vencida_se_procesa_como_nueva()
    {
        var clave = Guid.NewGuid().ToString();
        await EnviarAsync(clave, "a");

        _reloj.Avanzar(TimeSpan.FromHours(24) + TimeSpan.FromMinutes(1));
        var respuesta = await EnviarAsync(clave, "otro cuerpo");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Created);
        respuesta.Headers.Contains("Idempotent-Replayed").ShouldBeFalse();
        _api.Contador.Total.ShouldBe(2);
        (await RegistrosConClaveAsync(clave)).ShouldBe(1);
    }
}
