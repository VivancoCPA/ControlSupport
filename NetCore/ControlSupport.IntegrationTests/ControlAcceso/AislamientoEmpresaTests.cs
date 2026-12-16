using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.ControlAcceso;

/// <summary>Spec control-acceso: 404 por id, 403 explícito y última defensa al guardar (design D3, D4).</summary>
public sealed class AislamientoEmpresaTests : IDisposable
{
    private const string Base = "/api/v1/pruebas-protegidas/aislamiento";

    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public AislamientoEmpresaTests(BaseDatosFixture baseDatos)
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
    public async Task El_listado_solo_trae_las_sedes_de_la_empresa()
    {
        var escenario = await CrearEscenarioAsync();

        var ids = await (await EnviarAsync(HttpMethod.Get, $"{Base}/sedes", escenario.Token)).Content
            .ReadFromJsonAsync<List<Guid>>(Cancelacion);

        ids.ShouldNotBeNull();
        ids.ShouldContain(escenario.SedeA.Id);
        ids.ShouldNotContain(escenario.SedeB.Id);
    }

    [Fact]
    public async Task Pedir_una_sede_de_otra_empresa_por_id_responde_404()
    {
        var escenario = await CrearEscenarioAsync();

        var respuesta = await EnviarAsync(HttpMethod.Get, $"{Base}/sedes/{escenario.SedeB.Id}", escenario.Token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await respuesta.LeerCodigoAsync()).ShouldBe("RECURSO_NO_ENCONTRADO");
    }

    [Fact]
    public async Task Modificar_una_sede_de_otra_empresa_responde_404_y_no_cambia()
    {
        var escenario = await CrearEscenarioAsync();

        var respuesta = await EnviarAsync(HttpMethod.Put, $"{Base}/sedes/{escenario.SedeB.Id}", escenario.Token, new { nombre = "Tomada" });

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await respuesta.LeerCodigoAsync()).ShouldBe("RECURSO_NO_ENCONTRADO");
        await using var contexto = _escenario.NuevoContexto();
        (await contexto.Locations.SingleAsync(sede => sede.Id == escenario.SedeB.Id, Cancelacion)).Nombre.ShouldBe("Sede B");
    }

    [Fact]
    public async Task Un_cuerpo_con_una_sede_de_otra_empresa_responde_403()
    {
        var escenario = await CrearEscenarioAsync();

        var respuesta = await EnviarAsync(HttpMethod.Post, $"{Base}/movimientos", escenario.Token, new { locationId = escenario.SedeB.Id });

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
        _api.Contador.Total.ShouldBe(0);
    }

    [Fact]
    public async Task Un_cuerpo_con_una_sede_propia_se_procesa()
    {
        var escenario = await CrearEscenarioAsync();

        var respuesta = await EnviarAsync(HttpMethod.Post, $"{Base}/movimientos", escenario.Token, new { locationId = escenario.SedeA.Id });

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _api.Contador.Total.ShouldBe(1);
    }

    [Fact]
    public async Task Un_cuerpo_con_una_sede_inexistente_responde_404()
    {
        var escenario = await CrearEscenarioAsync();

        var respuesta = await EnviarAsync(HttpMethod.Post, $"{Base}/movimientos", escenario.Token, new { locationId = Guid.CreateVersion7() });

        respuesta.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await respuesta.LeerCodigoAsync()).ShouldBe("RECURSO_NO_ENCONTRADO");
    }

    [Fact]
    public async Task Una_ruta_con_otra_empresa_responde_403()
    {
        var escenario = await CrearEscenarioAsync();

        var respuesta = await EnviarAsync(HttpMethod.Post, $"{Base}/empresas/{escenario.EmpresaB.Id}/operaciones", escenario.Token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
        _api.Contador.Total.ShouldBe(0);
    }

    [Fact]
    public async Task Guardar_un_dato_de_otra_empresa_sin_verificar_responde_403_y_no_guarda()
    {
        var escenario = await CrearEscenarioAsync();
        var nombre = $"Intrusa {Guid.NewGuid():N}";

        var respuesta = await EnviarAsync(HttpMethod.Post, $"{Base}/sedes-sin-verificar", escenario.Token,
            new { empresaId = escenario.EmpresaB.Id, nombre });

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
        await using var contexto = _escenario.NuevoContexto();
        (await contexto.Locations.CountAsync(sede => sede.Nombre == nombre, Cancelacion)).ShouldBe(0);
    }

    private async Task<Escenario> CrearEscenarioAsync()
    {
        var empresaA = await _escenario.CrearEmpresaAsync("A");
        var sedeA = await _escenario.CrearSedeAsync(empresaA, "A1", "Sede A");
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var sedeB = await _escenario.CrearSedeAsync(empresaB, "B1", "Sede B");
        var usuario = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(usuario, empresaA, Roles.AnalistaIt, sedeA);
        var token = TokensDePrueba.Emitir(new DatosAccessToken(usuario.Id, usuario.Email, empresaA.Id, sedeA.Id, [Roles.AnalistaIt]));
        return new Escenario(token, sedeA, empresaB, sedeB);
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string ruta, string token, object? cuerpo = null)
    {
        var peticion = new HttpRequestMessage(metodo, ruta) { Content = cuerpo is null ? null : JsonContent.Create(cuerpo) };
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _cliente.SendAsync(peticion, Cancelacion);
    }

    private sealed record Escenario(string Token, Location SedeA, Empresa EmpresaB, Location SedeB);
}
