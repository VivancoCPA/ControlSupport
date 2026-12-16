using System.Net;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>Spec autenticacion: revocación de todas las sesiones de un usuario (RF-SEG-09).</summary>
public sealed class RevocarSesionesUsuarioTests : IDisposable
{
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public RevocarSesionesUsuarioTests(BaseDatosFixture baseDatos)
    {
        _api = new ApiFactory(baseDatos);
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
    public async Task El_admin_revoca_todas_las_sesiones_del_usuario()
    {
        var (afectado, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var sesion1 = (await _cliente.LoginAsync(afectado.Email)).LeerCookieRefresh()!;
        var sesion2 = (await _cliente.LoginAsync(afectado.Email)).LeerCookieRefresh()!;
        var (admin, tokenAdmin) = await IniciarSesionConRolAsync(Roles.AdminSistema);

        var respuesta = await RevocarAsync(afectado.Id, tokenAdmin);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _cliente.PostConCookieAsync("/api/v1/auth/refresh", sesion1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await _cliente.PostConCookieAsync("/api/v1/auth/refresh", sesion2)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await using var contexto = _escenario.NuevoContexto();
        (await contexto.RefreshTokens.Where(fila => fila.UsuarioId == afectado.Id).Select(fila => fila.MotivoRevocacion).ToListAsync(Cancelacion))
            .ShouldAllBe(motivo => motivo == MotivosRevocacion.RevocacionAdmin);
        (await _escenario.LeerAuditoriaAsync(afectado.Id)).ShouldContain(registro =>
            registro.Accion == AccionesAuditoria.SesionesRevocadas && registro.EntidadId == afectado.Id && registro.UsuarioId == admin.Id);
    }

    [Fact]
    public async Task Sin_rol_de_administracion_responde_403_y_las_sesiones_siguen_vigentes()
    {
        var (afectado, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var sesion = (await _cliente.LoginAsync(afectado.Email)).LeerCookieRefresh()!;
        var (_, tokenJefatura) = await IniciarSesionConRolAsync(Roles.JefaturaIt);

        var respuesta = await RevocarAsync(afectado.Id, tokenJefatura);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
        (await _cliente.PostConCookieAsync("/api/v1/auth/refresh", sesion)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Un_usuario_inexistente_responde_404()
    {
        var (_, tokenAdmin) = await IniciarSesionConRolAsync(Roles.AdminSistema);

        var respuesta = await RevocarAsync(Guid.CreateVersion7(), tokenAdmin);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await respuesta.LeerCodigoAsync()).ShouldBe("RECURSO_NO_ENCONTRADO");
    }

    private Task<HttpResponseMessage> RevocarAsync(Guid usuarioId, string accessToken) =>
        _cliente.PostConCookieAsync($"/api/v1/auth/usuarios/{usuarioId}/revocar-sesiones", null, accessToken: accessToken);

    private async Task<(Usuario Usuario, string Token)> IniciarSesionConRolAsync(string rol)
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync(rol);
        var login = await _cliente.LoginAsync(usuario.Email);
        return (usuario, (await login.LeerJsonAsync()).GetProperty("accessToken").GetString()!);
    }
}
