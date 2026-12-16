using System.Net;
using System.Text.Json;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>
/// Spec autenticacion: inicio de sesión, cookie de refresh, mensaje genérico, bloqueo por intentos y
/// selección de contexto (HU-SEG-01; design D4, D6, D7).
/// </summary>
public sealed class IniciarSesionTests : IDisposable
{
    private readonly RelojControlable _reloj = new();
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public IniciarSesionTests(BaseDatosFixture baseDatos)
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
    public async Task Login_correcto_entrega_el_access_token_con_el_contexto_y_la_cookie_de_refresh()
    {
        var (usuario, empresa, sede) = await _escenario.CrearUsuarioConUnContextoAsync(Roles.AnalistaIt);

        var respuesta = await _cliente.LoginAsync(usuario.Email);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cuerpo = await respuesta.LeerJsonAsync();
        var token = cuerpo.GetProperty("accessToken").GetString()!;
        var claims = ClienteAutenticacion.LeerClaims(token);
        claims.GetProperty("sub").GetString().ShouldBe(usuario.Id.ToString());
        claims.GetProperty("empresa_id").GetString().ShouldBe(empresa.Id.ToString());
        claims.GetProperty("location_id").GetString().ShouldBe(sede.Id.ToString());
        LeerRoles(claims).ShouldBe(["ANALISTA_IT"]);
        (claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64()).ShouldBe(15 * 60);
        cuerpo.GetProperty("requiereSeleccionContexto").GetBoolean().ShouldBeFalse();
        cuerpo.GetProperty("usuario").GetProperty("nombreCompleto").GetString().ShouldBe(usuario.NombreCompleto);
        cuerpo.GetProperty("preferencias").GetProperty("tema").GetString().ShouldBe("SYSTEM");

        var setCookie = respuesta.LeerSetCookieRefresh().ShouldNotBeNull();
        setCookie.ShouldContain("httponly", Case.Insensitive);
        setCookie.ShouldContain("secure", Case.Insensitive);
        setCookie.ShouldContain("samesite=strict", Case.Insensitive);
        setCookie.ShouldContain("path=/api/v1/auth", Case.Insensitive);
        var refresh = respuesta.LeerCookieRefresh()!;
        (await respuesta.Content.ReadAsStringAsync(Cancelacion)).ShouldNotContain(refresh);

        await using var contexto = _escenario.NuevoContexto();
        var guardado = await contexto.RefreshTokens.SingleAsync(fila => fila.UsuarioId == usuario.Id, Cancelacion);
        guardado.TokenHash.ShouldBe(TokensOpacos.Hash(refresh));
        guardado.TokenHash.ShouldNotBe(refresh);
    }

    [Fact]
    public async Task El_login_correcto_no_genera_un_registro_de_cambio_del_usuario()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();

        (await _cliente.LoginAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await _escenario.LeerAuditoriaAsync(usuario.Id))
            .ShouldNotContain(registro => registro.Accion == AccionesAuditoria.Actualizar && registro.EntidadTipo == "usuario");
    }

    [Fact]
    public async Task El_correo_no_distingue_mayusculas()
    {
        var usuario = await CrearUsuarioConEmailAsync($"ana.{Guid.NewGuid():N}@empresa.pe");

        var respuesta = await _cliente.LoginAsync(usuario.Email.ToUpperInvariant());

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Correo_inexistente_y_contrasena_incorrecta_responden_igual()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();

        var inexistente = await _cliente.LoginAsync($"nadie{Guid.NewGuid():N}@prueba.pe");
        var incorrecta = await _cliente.LoginAsync(usuario.Email, "OtraClave2026");

        inexistente.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        incorrecta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var cuerpoInexistente = await inexistente.LeerJsonAsync();
        var cuerpoIncorrecta = await incorrecta.LeerJsonAsync();
        cuerpoInexistente.GetProperty("code").GetString().ShouldBe("CREDENCIALES_INVALIDAS");
        cuerpoIncorrecta.GetProperty("code").GetString().ShouldBe("CREDENCIALES_INVALIDAS");
        cuerpoInexistente.GetProperty("title").GetString().ShouldBe(cuerpoIncorrecta.GetProperty("title").GetString());
        inexistente.LeerSetCookieRefresh().ShouldBeNull();
    }

    [Fact]
    public async Task Usuario_inactivo_no_puede_ingresar()
    {
        var empresa = await _escenario.CrearEmpresaAsync();
        var sede = await _escenario.CrearSedeAsync(empresa, "S1");
        var usuario = await _escenario.CrearUsuarioAsync(estado: EstadoRegistro.Inactivo);
        await _escenario.AsignarRolAsync(usuario, empresa, Roles.AnalistaIt, sede);

        var respuesta = await _cliente.LoginAsync(usuario.Email);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("CREDENCIALES_INVALIDAS");
        respuesta.LeerSetCookieRefresh().ShouldBeNull();
    }

    [Fact]
    public async Task Cinco_fallos_bloquean_la_cuenta_y_registran_el_evento()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();

        for (var intento = 0; intento < 5; intento++)
        {
            (await _cliente.LoginAsync(usuario.Email, "OtraClave2026")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        await using var contexto = _escenario.NuevoContexto();
        var guardado = await contexto.Usuarios.SingleAsync(fila => fila.Id == usuario.Id, Cancelacion);
        guardado.BloqueadoHasta.ShouldNotBeNull().ShouldBe(_reloj.UtcNow.AddMinutes(15), TimeSpan.FromSeconds(1));
        var registros = await _escenario.LeerAuditoriaAsync(usuario.Id);
        registros.ShouldContain(registro => registro.Accion == AccionesAuditoria.CuentaBloqueada
            && registro.EntidadId == usuario.Id && registro.DatosDespues!.Contains(usuario.Email));
        registros.Count(registro => registro.Accion == AccionesAuditoria.LoginFallido).ShouldBe(5);
    }

    [Fact]
    public async Task Con_la_cuenta_bloqueada_ni_la_contrasena_correcta_permite_ingresar()
    {
        var usuario = await BloquearAsync();
        _reloj.Avanzar(TimeSpan.FromMinutes(5));

        var respuesta = await _cliente.LoginAsync(usuario.Email);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("CREDENCIALES_INVALIDAS");
    }

    [Fact]
    public async Task Vencido_el_bloqueo_ingresa_y_el_contador_vuelve_a_cero()
    {
        var usuario = await BloquearAsync();
        _reloj.Avanzar(TimeSpan.FromMinutes(16));

        var respuesta = await _cliente.LoginAsync(usuario.Email);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var contexto = _escenario.NuevoContexto();
        var guardado = await contexto.Usuarios.SingleAsync(fila => fila.Id == usuario.Id, Cancelacion);
        guardado.IntentosFallidos.ShouldBe(0);
        guardado.BloqueadoHasta.ShouldBeNull();
        guardado.UltimoAcceso.ShouldNotBeNull();
    }

    [Fact]
    public async Task Un_login_correcto_reinicia_el_contador()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();

        for (var intento = 0; intento < 3; intento++)
        {
            await _cliente.LoginAsync(usuario.Email, "OtraClave2026");
        }

        (await _cliente.LoginAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.OK);
        for (var intento = 0; intento < 4; intento++)
        {
            await _cliente.LoginAsync(usuario.Email, "OtraClave2026");
        }

        (await _cliente.LoginAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Con_dos_sedes_pide_elegir_contexto_y_emite_la_sede_por_defecto()
    {
        var empresa = await _escenario.CrearEmpresaAsync("Norte");
        var sedeA = await _escenario.CrearSedeAsync(empresa, "A1", "Almacén");
        var sedeB = await _escenario.CrearSedeAsync(empresa, "B1", "Balanza");
        var usuario = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(usuario, empresa, Roles.JefaturaIt, sedeB);

        var respuesta = await _cliente.LoginAsync(usuario.Email);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cuerpo = await respuesta.LeerJsonAsync();
        cuerpo.GetProperty("requiereSeleccionContexto").GetBoolean().ShouldBeTrue();
        cuerpo.GetProperty("contextos").EnumerateArray().Select(contexto => contexto.GetProperty("locationId").GetGuid())
            .ShouldBe([sedeA.Id, sedeB.Id]);
        var claims = ClienteAutenticacion.LeerClaims(cuerpo.GetProperty("accessToken").GetString()!);
        claims.GetProperty("location_id").GetString().ShouldBe(sedeB.Id.ToString());
    }

    [Fact]
    public async Task Sin_contextos_disponibles_no_puede_ingresar()
    {
        var empresa = await _escenario.CrearEmpresaAsync(estado: EstadoRegistro.Inactivo);
        var sede = await _escenario.CrearSedeAsync(empresa, "S1");
        var usuario = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(usuario, empresa, Roles.AnalistaIt, sede);

        var respuesta = await _cliente.LoginAsync(usuario.Email);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("CREDENCIALES_INVALIDAS");
    }

    [Fact]
    public async Task Correo_sin_formato_responde_400_en_el_campo()
    {
        var respuesta = await _cliente.LoginAsync("no-es-un-correo");

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty("email", out _).ShouldBeTrue();
    }

    private async Task<Usuario> CrearUsuarioConEmailAsync(string email)
    {
        var empresa = await _escenario.CrearEmpresaAsync();
        var sede = await _escenario.CrearSedeAsync(empresa, "S1");
        var usuario = await _escenario.CrearUsuarioAsync(email: email);
        await _escenario.AsignarRolAsync(usuario, empresa, Roles.AnalistaIt, sede);
        return usuario;
    }

    private async Task<Usuario> BloquearAsync()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        for (var intento = 0; intento < 5; intento++)
        {
            await _cliente.LoginAsync(usuario.Email, "OtraClave2026");
        }

        return usuario;
    }

    private static List<string?> LeerRoles(JsonElement claims) =>
        claims.GetProperty("roles").ValueKind == JsonValueKind.Array
            ? claims.GetProperty("roles").EnumerateArray().Select(rol => rol.GetString()).ToList()
            : [claims.GetProperty("roles").GetString()];
}
