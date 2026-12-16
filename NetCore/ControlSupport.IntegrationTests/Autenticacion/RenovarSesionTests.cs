using System.Net;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>
/// Spec autenticacion: renovación rotativa, detección de reutilización y cierre de sesión
/// (HU-SEG-01 CA4; RF-SEG-09; design D5; DIAGRAMAS §11).
/// </summary>
public sealed class RenovarSesionTests : IDisposable
{
    private const string RutaRefresh = "/api/v1/auth/refresh";
    private const string RutaLogout = "/api/v1/auth/logout";

    private readonly RelojControlable _reloj = new();
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public RenovarSesionTests(BaseDatosFixture baseDatos)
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
    public async Task Renovacion_correcta_rota_el_token()
    {
        var (_, r1) = await IniciarSesionAsync();

        var respuesta = await _cliente.PostConCookieAsync(RutaRefresh, r1);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await respuesta.LeerJsonAsync()).GetProperty("accessToken").GetString().ShouldNotBeNullOrEmpty();
        var r2 = respuesta.LeerCookieRefresh().ShouldNotBeNull();
        r2.ShouldNotBe(r1);
        await using var contexto = _escenario.NuevoContexto();
        var anterior = await contexto.RefreshTokens.SingleAsync(fila => fila.TokenHash == TokensOpacos.Hash(r1), Cancelacion);
        var nuevo = await contexto.RefreshTokens.SingleAsync(fila => fila.TokenHash == TokensOpacos.Hash(r2), Cancelacion);
        anterior.MotivoRevocacion.ShouldBe(MotivosRevocacion.Rotado);
        anterior.ReemplazadoPorId.ShouldBe(nuevo.Id);
        nuevo.FamiliaId.ShouldBe(anterior.FamiliaId);
    }

    [Fact]
    public async Task La_rotacion_no_genera_registros_de_cambio()
    {
        var (usuario, r1) = await IniciarSesionAsync();

        (await _cliente.PostConCookieAsync(RutaRefresh, r1)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var contexto = _escenario.NuevoContexto();
        (await contexto.Auditorias.CountAsync(registro => registro.EntidadTipo == "refresh_token", Cancelacion)).ShouldBe(0);
        (await _escenario.LeerAuditoriaAsync(usuario.Id)).ShouldNotContain(registro => registro.Accion == AccionesAuditoria.Actualizar);
    }

    [Fact]
    public async Task Sin_cookie_responde_sesion_invalida()
    {
        var respuesta = await _cliente.PostConCookieAsync(RutaRefresh, cookieRefresh: null);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("SESION_INVALIDA");
    }

    [Fact]
    public async Task Refresh_token_vencido_responde_401_y_borra_la_cookie()
    {
        var (_, r1) = await IniciarSesionAsync();
        _reloj.Avanzar(TimeSpan.FromDays(8));

        var respuesta = await _cliente.PostConCookieAsync(RutaRefresh, r1);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("SESION_INVALIDA");
        respuesta.LeerSetCookieRefresh().ShouldNotBeNull().ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
    }

    [Fact]
    public async Task Usuario_inactivado_no_puede_renovar()
    {
        var (usuario, r1) = await IniciarSesionAsync();
        await using (var contexto = _escenario.NuevoContexto())
        {
            await contexto.Usuarios.Where(fila => fila.Id == usuario.Id)
                .ExecuteUpdateAsync(fila => fila.SetProperty(u => u.Estado, EstadoRegistro.Inactivo), Cancelacion);
        }

        var respuesta = await _cliente.PostConCookieAsync(RutaRefresh, r1);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await respuesta.LeerCodigoAsync()).ShouldBe("SESION_INVALIDA");
    }

    [Fact]
    public async Task Reutilizar_un_token_rotado_pasada_la_gracia_revoca_la_familia()
    {
        var (usuario, r1) = await IniciarSesionAsync();
        var r2 = (await _cliente.PostConCookieAsync(RutaRefresh, r1)).LeerCookieRefresh()!;
        _reloj.Avanzar(TimeSpan.FromSeconds(11));

        var reutilizacion = await _cliente.PostConCookieAsync(RutaRefresh, r1);

        reutilizacion.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await reutilizacion.LeerCodigoAsync()).ShouldBe("SESION_INVALIDA");
        var conR2 = await _cliente.PostConCookieAsync(RutaRefresh, r2);
        conR2.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _escenario.LeerAuditoriaAsync(usuario.Id)).ShouldContain(registro =>
            registro.Accion == AccionesAuditoria.ReutilizacionRefreshToken && registro.EntidadId == usuario.Id);
        await using var contexto = _escenario.NuevoContexto();
        (await contexto.RefreshTokens.SingleAsync(fila => fila.TokenHash == TokensOpacos.Hash(r2), Cancelacion))
            .MotivoRevocacion.ShouldBe(MotivosRevocacion.Reutilizacion);
    }

    [Fact]
    public async Task Otra_sesion_del_mismo_usuario_sigue_renovando()
    {
        var (usuario, r1) = await IniciarSesionAsync();
        var otraSesion = (await _cliente.LoginAsync(usuario.Email)).LeerCookieRefresh()!;
        await _cliente.PostConCookieAsync(RutaRefresh, r1);
        _reloj.Avanzar(TimeSpan.FromSeconds(11));
        await _cliente.PostConCookieAsync(RutaRefresh, r1);

        var respuesta = await _cliente.PostConCookieAsync(RutaRefresh, otraSesion);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Dos_renovaciones_simultaneas_solo_una_obtiene_token_y_la_familia_sigue_viva()
    {
        var (_, r1) = await IniciarSesionAsync();

        var respuestas = await Task.WhenAll(
            _cliente.PostConCookieAsync(RutaRefresh, r1),
            _cliente.PostConCookieAsync(RutaRefresh, r1));

        respuestas.Count(respuesta => respuesta.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        var rechazada = respuestas.Single(respuesta => respuesta.StatusCode != HttpStatusCode.OK);
        rechazada.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await rechazada.LeerCodigoAsync()).ShouldBe("SESION_INVALIDA");
        rechazada.LeerSetCookieRefresh().ShouldBeNull();
        var nuevo = respuestas.Single(respuesta => respuesta.StatusCode == HttpStatusCode.OK).LeerCookieRefresh()!;
        (await _cliente.PostConCookieAsync(RutaRefresh, nuevo)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Logout_revoca_el_token_y_borra_la_cookie()
    {
        var (usuario, r1) = await IniciarSesionAsync();

        var logout = await _cliente.PostConCookieAsync(RutaLogout, r1);

        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        logout.LeerSetCookieRefresh().ShouldNotBeNull().ShouldContain("expires=Thu, 01 Jan 1970", Case.Insensitive);
        (await _cliente.PostConCookieAsync(RutaRefresh, r1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _escenario.LeerAuditoriaAsync(usuario.Id)).ShouldContain(registro =>
            registro.Accion == AccionesAuditoria.SesionCerrada && registro.EntidadId == usuario.Id);
    }

    [Fact]
    public async Task Logout_sin_cookie_responde_204()
    {
        var respuesta = await _cliente.PostConCookieAsync(RutaLogout, cookieRefresh: null);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<(Usuario Usuario, string Refresh)> IniciarSesionAsync()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var login = await _cliente.LoginAsync(usuario.Email);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (usuario, login.LeerCookieRefresh()!);
    }
}
