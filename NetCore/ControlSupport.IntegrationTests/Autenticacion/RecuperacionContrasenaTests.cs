using System.Net;
using System.Net.Http.Json;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>
/// Spec autenticacion: solicitud de recuperación, restablecimiento con el token y política de contraseña
/// (RF-SEG-02; HU-SEG-02; design D8, D9).
/// </summary>
public sealed class RecuperacionContrasenaTests : IDisposable
{
    private const string RutaRecuperar = "/api/v1/auth/recuperar-contrasena";
    private const string RutaRestablecer = "/api/v1/auth/restablecer-contrasena";
    private const string ContrasenaNueva = "NuevaClave2027";

    private readonly RelojControlable _reloj = new();
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public RecuperacionContrasenaTests(BaseDatosFixture baseDatos)
    {
        _api = new ApiFactory(baseDatos, servicios: services => services.AddSingleton<IClock>(_reloj));
        _cliente = _api.CreateClient();
        _escenario = new EscenarioIdentidad(baseDatos);
    }

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _cliente.Dispose();
        _api.Dispose();
    }

    [Fact]
    public async Task Correo_existente_recibe_un_enlace_y_solo_se_guarda_el_hash()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();

        var respuesta = await PedirRecuperacionAsync(usuario.Email);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var correo = await _api.Correos.EsperarAsync(usuario.Email);
        correo.CuerpoTexto.ShouldContain($"{ApiFactory.UrlWeb}/restablecer-contrasena?token=");
        var token = ExtraerToken(correo.CuerpoTexto);
        await using var contexto = _escenario.NuevoContexto();
        var guardado = await contexto.TokensRecuperacion.SingleAsync(fila => fila.UsuarioId == usuario.Id, Cancelacion);
        guardado.TokenHash.ShouldBe(TokensOpacos.Hash(token));
        guardado.ExpiraEn.ShouldBe(_reloj.UtcNow.AddMinutes(60), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Correo_inexistente_responde_igual_y_no_envia_nada()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var inexistente = $"nadie{Guid.NewGuid():N}@prueba.pe";

        var respuestaExistente = await PedirRecuperacionAsync(usuario.Email);
        var respuestaInexistente = await PedirRecuperacionAsync(inexistente);

        respuestaInexistente.StatusCode.ShouldBe(respuestaExistente.StatusCode);
        (await respuestaInexistente.Content.ReadAsStringAsync(Cancelacion)).ShouldBe(await respuestaExistente.Content.ReadAsStringAsync(Cancelacion));
        await _api.Correos.EsperarAsync(usuario.Email);
        _api.Correos.Enviados.ShouldNotContain(correo => correo.Destinatario == inexistente);
    }

    [Fact]
    public async Task Un_segundo_pedido_invalida_el_primer_token()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        await PedirRecuperacionAsync(usuario.Email);
        var t1 = ExtraerToken((await _api.Correos.EsperarAsync(usuario.Email)).CuerpoTexto);
        await PedirRecuperacionAsync(usuario.Email);
        var t2 = ExtraerToken((await _api.Correos.EsperarAsync(usuario.Email, cantidad: 2)).CuerpoTexto);

        (await RestablecerAsync(t1, ContrasenaNueva)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RestablecerAsync(t2, ContrasenaNueva)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Restablecer_cambia_la_contrasena_desbloquea_y_cierra_las_sesiones()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var sesionAbierta = (await _cliente.LoginAsync(usuario.Email)).LeerCookieRefresh()!;
        for (var intento = 0; intento < 5; intento++)
        {
            await _cliente.LoginAsync(usuario.Email, "OtraClave2026");
        }

        var token = await ObtenerTokenAsync(usuario);
        _reloj.Avanzar(TimeSpan.FromMinutes(10));

        var respuesta = await RestablecerAsync(token, ContrasenaNueva);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _cliente.LoginAsync(usuario.Email, ContrasenaNueva)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _cliente.LoginAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _cliente.PostConCookieAsync("/api/v1/auth/refresh", sesionAbierta)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var contexto = _escenario.NuevoContexto();
        (await contexto.RefreshTokens.SingleAsync(fila => fila.TokenHash == TokensOpacos.Hash(sesionAbierta), Cancelacion))
            .MotivoRevocacion.ShouldBe(MotivosRevocacion.Restablecimiento);
        (await _escenario.LeerAuditoriaAsync(usuario.Id)).ShouldContain(registro =>
            registro.Accion == AccionesAuditoria.ContrasenaRestablecida && registro.EntidadId == usuario.Id);
    }

    [Fact]
    public async Task El_cambio_de_contrasena_queda_auditado_sin_el_hash()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var token = await ObtenerTokenAsync(usuario);

        (await RestablecerAsync(token, ContrasenaNueva)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var cambio = (await _escenario.LeerAuditoriaAsync(usuario.Id))
            .Single(registro => registro.Accion == AccionesAuditoria.Actualizar && registro.EntidadTipo == "usuario");
        cambio.DatosAntes.ShouldBe("{\"password_hash\": \"***\"}");
        cambio.DatosDespues.ShouldBe("{\"password_hash\": \"***\"}");
        await using var contexto = _escenario.NuevoContexto();
        var hash = (await contexto.Usuarios.AsNoTracking().SingleAsync(fila => fila.Id == usuario.Id, Cancelacion)).PasswordHash;
        cambio.DatosDespues!.ShouldNotContain(hash);
    }

    [Fact]
    public async Task Un_token_usado_no_sirve_otra_vez()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var token = await ObtenerTokenAsync(usuario);
        await RestablecerAsync(token, ContrasenaNueva);

        var respuesta = await RestablecerAsync(token, "OtraNueva2028");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("TOKEN_RECUPERACION_INVALIDO");
    }

    [Fact]
    public async Task Un_token_vencido_no_cambia_la_contrasena()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var token = await ObtenerTokenAsync(usuario);
        _reloj.Avanzar(TimeSpan.FromMinutes(61));

        var respuesta = await RestablecerAsync(token, ContrasenaNueva);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("TOKEN_RECUPERACION_INVALIDO");
        (await _cliente.LoginAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Una_contrasena_fuera_de_la_politica_se_rechaza_y_el_token_sigue_vigente()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var token = await ObtenerTokenAsync(usuario);

        var respuesta = await RestablecerAsync(token, "corta1A");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty("nuevaContrasena", out _).ShouldBeTrue();
        (await RestablecerAsync(token, ContrasenaNueva)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Una_contrasena_igual_al_correo_se_rechaza_en_el_campo()
    {
        var email = $"Clave{Guid.NewGuid():N}1@prueba.pe".ToLowerInvariant();
        var empresa = await _escenario.CrearEmpresaAsync();
        var sede = await _escenario.CrearSedeAsync(empresa, "S1");
        var usuario = await _escenario.CrearUsuarioAsync(email: email);
        await _escenario.AsignarRolAsync(usuario, empresa, Roles.AnalistaIt, sede);
        var token = await ObtenerTokenAsync(usuario);

        var respuesta = await RestablecerAsync(token, email.ToUpperInvariant()[..1] + email[1..]);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty("nuevaContrasena", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task La_politica_se_consulta_sin_token()
    {
        var respuesta = await _cliente.GetAsync(new Uri("/api/v1/auth/politica-contrasena", UriKind.Relative), Cancelacion);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var politica = await respuesta.LeerJsonAsync();
        politica.GetProperty("longitudMinima").GetInt32().ShouldBe(10);
        politica.GetProperty("longitudMaxima").GetInt32().ShouldBe(128);
        politica.GetProperty("requiereDigito").GetBoolean().ShouldBeTrue();
    }

    private Task<HttpResponseMessage> PedirRecuperacionAsync(string email) =>
        _cliente.PostAsJsonAsync(RutaRecuperar, new { email }, Cancelacion);

    private Task<HttpResponseMessage> RestablecerAsync(string token, string nuevaContrasena) =>
        _cliente.PostAsJsonAsync(RutaRestablecer, new { token, nuevaContrasena }, Cancelacion);

    private async Task<string> ObtenerTokenAsync(Usuario usuario)
    {
        var anteriores = _api.Correos.Enviados.Count(correo => correo.Destinatario == usuario.Email);
        (await PedirRecuperacionAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        return ExtraerToken((await _api.Correos.EsperarAsync(usuario.Email, anteriores + 1)).CuerpoTexto);
    }

    private static string ExtraerToken(string cuerpo)
    {
        const string Marca = "?token=";
        var inicio = cuerpo.IndexOf(Marca, StringComparison.Ordinal) + Marca.Length;
        var fin = cuerpo.IndexOfAny(['\r', '\n'], inicio);
        return Uri.UnescapeDataString(cuerpo[inicio..(fin < 0 ? cuerpo.Length : fin)]);
    }
}
