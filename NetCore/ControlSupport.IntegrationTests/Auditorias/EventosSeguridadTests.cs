using System.Net;
using System.Text;
using System.Text.Json;
using ControlSupport.Api.Common.Tiempo;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ControlSupport.IntegrationTests.Auditorias;

/// <summary>Spec auditoria: eventos de seguridad y eventos explícitos de operaciones masivas (design D6).</summary>
public sealed class EventosSeguridadTests : IDisposable
{
    private readonly RelojControlable _reloj = new();
    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public EventosSeguridadTests(BaseDatosFixture baseDatos)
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
    public async Task Login_con_un_correo_desconocido_deja_un_registro_sin_usuario_ni_empresa()
    {
        var email = $"nadie{Guid.NewGuid():N}@prueba.pe";

        var http = await LoginDesdeAsync("10.0.0.9", email);

        http.Response.StatusCode.ShouldBe(StatusCodes.Status401Unauthorized);
        await using var contexto = _escenario.NuevoContexto();
        var registro = (await contexto.Auditorias.AsNoTracking()
            .Where(fila => fila.Accion == AccionesAuditoria.LoginFallido && fila.UsuarioId == null && fila.EntidadId == null)
            .ToListAsync(Cancelacion))
            .Where(registro => Datos(registro.DatosDespues)["email"].GetString() == email)
            .ShouldHaveSingleItem();
        registro.EmpresaId.ShouldBeNull();
        registro.Ip.ShouldBe("10.0.0.9");
        registro.Origen.ShouldBe(OrigenesAuditoria.Web);
        registro.FechaHora.ShouldBe(_reloj.UtcNow, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Login_con_la_cuenta_bloqueada_deja_login_fallido()
    {
        var (usuario, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        for (var intento = 0; intento < 5; intento++)
        {
            await _cliente.LoginAsync(usuario.Email, "OtraClave2026");
        }

        (await _cliente.LoginAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var registros = await _escenario.LeerAuditoriaAsync(usuario.Id);
        registros.Count(registro => registro.Accion == AccionesAuditoria.LoginFallido).ShouldBe(6);
        registros.Count(registro => registro.Accion == AccionesAuditoria.CuentaBloqueada).ShouldBe(1);
        registros.ShouldAllBe(registro => registro.EmpresaId == null);
    }

    [Fact]
    public async Task Login_correcto_deja_login_exitoso_con_la_empresa()
    {
        var (usuario, empresa, _) = await _escenario.CrearUsuarioConUnContextoAsync();

        (await _cliente.LoginAsync(usuario.Email)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var registro = (await _escenario.LeerAuditoriaAsync(usuario.Id)).ShouldHaveSingleItem();
        registro.Accion.ShouldBe(AccionesAuditoria.LoginExitoso);
        registro.EmpresaId.ShouldBe(empresa.Id);
        registro.UsuarioId.ShouldBe(usuario.Id);
        Datos(registro.DatosDespues)["email"].GetString().ShouldBe(usuario.Email);
    }

    [Fact]
    public async Task Revocar_tres_sesiones_deja_un_solo_evento_con_la_cantidad()
    {
        var (afectado, _, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        for (var sesion = 0; sesion < 3; sesion++)
        {
            (await _cliente.LoginAsync(afectado.Email)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var (admin, empresaAdmin, _) = await _escenario.CrearUsuarioConUnContextoAsync(Roles.AdminSistema);
        var tokenAdmin = (await (await _cliente.LoginAsync(admin.Email)).LeerJsonAsync()).GetProperty("accessToken").GetString();

        var respuesta = await _cliente.PostConCookieAsync($"/api/v1/auth/usuarios/{afectado.Id}/revocar-sesiones", null, accessToken: tokenAdmin);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var registro = (await _escenario.LeerAuditoriaAsync(afectado.Id))
            .Where(fila => fila.Accion == AccionesAuditoria.SesionesRevocadas).ShouldHaveSingleItem();
        registro.EntidadId.ShouldBe(afectado.Id);
        registro.UsuarioId.ShouldBe(admin.Id);
        registro.EmpresaId.ShouldBe(empresaAdmin.Id);
        Datos(registro.DatosDespues)["sesiones_revocadas"].GetInt32().ShouldBe(3);
    }

    [Fact]
    public async Task Cambiar_de_contexto_deja_el_antes_y_el_despues()
    {
        var empresaA = await _escenario.CrearEmpresaAsync("A");
        var sedeA = await _escenario.CrearSedeAsync(empresaA, "A1");
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var sedeB = await _escenario.CrearSedeAsync(empresaB, "B1");
        var usuario = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(usuario, empresaA, Roles.JefaturaIt, sedeA);
        await _escenario.AsignarRolAsync(usuario, empresaB, Roles.AnalistaIt);
        var login = await _cliente.LoginAsync(usuario.Email);
        var token = (await login.LeerJsonAsync()).GetProperty("accessToken").GetString();

        var cambio = await _cliente.PostConCookieAsync("/api/v1/auth/contexto", login.LeerCookieRefresh(),
            new { empresaId = empresaB.Id, locationId = sedeB.Id }, token);

        cambio.StatusCode.ShouldBe(HttpStatusCode.OK);
        var registro = (await _escenario.LeerAuditoriaAsync(usuario.Id))
            .Where(fila => fila.Accion == AccionesAuditoria.ContextoCambiado).ShouldHaveSingleItem();
        registro.EmpresaId.ShouldBe(empresaB.Id);
        Datos(registro.DatosAntes)["empresa_id"].GetGuid().ShouldBe(empresaA.Id);
        Datos(registro.DatosAntes)["location_id"].GetGuid().ShouldBe(sedeA.Id);
        Datos(registro.DatosDespues)["empresa_id"].GetGuid().ShouldBe(empresaB.Id);
        Datos(registro.DatosDespues)["location_id"].GetGuid().ShouldBe(sedeB.Id);
    }

    [Fact]
    public async Task Cerrar_sesion_deja_el_evento_con_la_empresa_de_la_sesion()
    {
        var (usuario, empresa, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var refresh = (await _cliente.LoginAsync(usuario.Email)).LeerCookieRefresh();

        (await _cliente.PostConCookieAsync("/api/v1/auth/logout", refresh)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await _escenario.LeerAuditoriaAsync(usuario.Id))
            .Where(fila => fila.Accion == AccionesAuditoria.SesionCerrada).ShouldHaveSingleItem()
            .EmpresaId.ShouldBe(empresa.Id);
    }

    [Fact]
    public async Task Reutilizar_un_refresh_token_deja_el_evento_con_las_sesiones_revocadas()
    {
        var (usuario, empresa, _) = await _escenario.CrearUsuarioConUnContextoAsync();
        var r1 = (await _cliente.LoginAsync(usuario.Email)).LeerCookieRefresh();
        (await _cliente.PostConCookieAsync("/api/v1/auth/refresh", r1)).StatusCode.ShouldBe(HttpStatusCode.OK);
        _reloj.Avanzar(TimeSpan.FromMinutes(1));

        (await _cliente.PostConCookieAsync("/api/v1/auth/refresh", r1)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var registro = (await _escenario.LeerAuditoriaAsync(usuario.Id))
            .Where(fila => fila.Accion == AccionesAuditoria.ReutilizacionRefreshToken).ShouldHaveSingleItem();
        registro.EmpresaId.ShouldBe(empresa.Id);
        Datos(registro.DatosDespues)["sesiones_revocadas"].GetInt32().ShouldBe(1);
    }

    private static Dictionary<string, JsonElement> Datos(string? json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json!)!;

    // TestServer no asigna la IP remota: se envía la petición a mano para fijarla (como en LimitesPorUsuarioTests).
    private Task<HttpContext> LoginDesdeAsync(string ip, string email) =>
        _api.EnviarDesdeAsync(IPAddress.Parse(ip), HttpMethods.Post, "/api/v1/auth/login", request =>
        {
            var cuerpo = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { email, contrasena = "OtraClave2026" }));
            request.ContentType = "application/json";
            request.ContentLength = cuerpo.Length;
            request.Body = new MemoryStream(cuerpo);
            request.HttpContext.Features.Set<IRequestBodyPipeFeature>(new RequestBodyPipeFeature(request.HttpContext));
            request.HttpContext.Features.Set<IHttpRequestBodyDetectionFeature>(new ConCuerpo());
        });

    private sealed class ConCuerpo : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }
}
