using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Registro = ControlSupport.Api.Infrastructure.Persistencia.Transversales.Auditoria;

namespace ControlSupport.IntegrationTests.Auditorias;

/// <summary>Spec auditoria: consulta y visibilidad por empresa (design D9). Fechas en 2031 para aislarse de otras pruebas.</summary>
public sealed class ConsultaAuditoriaTests : IDisposable
{
    private const string Ruta = "/api/v1/auditoria";

    private readonly ApiFactory _api;
    private readonly HttpClient _cliente;
    private readonly EscenarioIdentidad _escenario;

    public ConsultaAuditoriaTests(BaseDatosFixture baseDatos)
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
    public async Task El_rango_de_fechas_trae_solo_el_dia_pedido_en_hora_de_Lima()
    {
        var escenario = await CrearEscenarioAsync();
        var entidad = Guid.CreateVersion7();
        await InsertarAsync(
            Nuevo(escenario.EmpresaA.Id, entidad, "2031-12-10T15:00:00Z"),
            Nuevo(escenario.EmpresaA.Id, entidad, "2031-12-11T15:00:00Z"),
            Nuevo(escenario.EmpresaA.Id, entidad, "2031-12-12T03:00:00Z"), // 11/12 a las 22:00 en Lima
            Nuevo(escenario.EmpresaA.Id, entidad, "2031-12-12T15:00:00Z"));

        var pagina = await ListarAsync(escenario.TokenAdmin, $"desde=2031-12-11T05:00:00Z&hasta=2031-12-12T05:00:00Z&entidadId={entidad}");

        pagina.GetProperty("total").GetInt32().ShouldBe(2);
        pagina.GetProperty("pagina").GetInt32().ShouldBe(1);
        pagina.GetProperty("tamano").GetInt32().ShouldBeGreaterThan(0);
        Fechas(pagina).ShouldBe([Fecha("2031-12-12T03:00:00Z"), Fecha("2031-12-11T15:00:00Z")]);
    }

    [Fact]
    public async Task El_orden_ascendente_se_elige_de_la_lista_blanca()
    {
        var escenario = await CrearEscenarioAsync();
        var entidad = Guid.CreateVersion7();
        await InsertarAsync(Nuevo(escenario.EmpresaA.Id, entidad, "2031-01-02T00:00:00Z"), Nuevo(escenario.EmpresaA.Id, entidad, "2031-01-01T00:00:00Z"));

        var pagina = await ListarAsync(escenario.TokenAdmin, $"orden=fecha_asc&entidadId={entidad}");

        Fechas(pagina).ShouldBe([Fecha("2031-01-01T00:00:00Z"), Fecha("2031-01-02T00:00:00Z")]);
    }

    [Fact]
    public async Task Filtra_por_accion_y_por_tipo_de_entidad()
    {
        var escenario = await CrearEscenarioAsync();
        var entidad = Guid.CreateVersion7();
        await InsertarAsync(
            Nuevo(escenario.EmpresaA.Id, entidad, "2031-02-01T00:00:00Z", AccionesAuditoria.LoginFallido, "usuario"),
            Nuevo(escenario.EmpresaA.Id, entidad, "2031-02-01T00:01:00Z", AccionesAuditoria.Crear, "location"));

        var porAccion = await ListarAsync(escenario.TokenAdmin, $"accion=LOGIN_FALLIDO&entidadId={entidad}");
        var porTipo = await ListarAsync(escenario.TokenAdmin, $"entidadTipo=location&entidadId={entidad}");

        Items(porAccion).Select(item => item.GetProperty("accion").GetString()).ShouldBe([AccionesAuditoria.LoginFallido]);
        Items(porTipo).Select(item => item.GetProperty("entidadTipo").GetString()).ShouldBe(["location"]);
    }

    [Fact]
    public async Task Filtra_por_nombre_o_correo_del_usuario_sin_distinguir_mayusculas()
    {
        var escenario = await CrearEscenarioAsync();
        var marca = Guid.NewGuid().ToString("N")[..8];
        var autor = await _escenario.CrearUsuarioAsync(email: $"zoila.{marca}@prueba.pe");
        await _escenario.AsignarRolAsync(autor, escenario.EmpresaA, Roles.AnalistaIt);
        await InsertarAsync(Nuevo(escenario.EmpresaA.Id, Guid.CreateVersion7(), "2031-03-01T00:00:00Z", usuarioId: autor.Id));

        var porCorreo = await ListarAsync(escenario.TokenAdmin, $"usuario=ZOILA.{marca.ToUpperInvariant()}");
        var porNombre = await ListarAsync(escenario.TokenAdmin, $"usuario=usuario%20de%20prueba&desde=2031-03-01T00:00:00Z&hasta=2031-03-02T00:00:00Z");

        var item = Items(porCorreo).ShouldHaveSingleItem();
        item.GetProperty("usuarioEmail").GetString().ShouldBe(autor.Email);
        item.GetProperty("usuarioNombre").GetString().ShouldBe("Usuario de prueba");
        Items(porNombre).ShouldContain(fila => fila.GetProperty("usuarioId").GetGuid() == autor.Id);
    }

    [Theory]
    [InlineData("accion=INVENTADA", "accion")]
    [InlineData("orden=nombre_asc", "orden")]
    [InlineData("desde=2031-12-12T00:00:00Z&hasta=2031-12-11T00:00:00Z", "desde")]
    public async Task Un_filtro_invalido_responde_400_en_el_campo(string query, string campo)
    {
        var escenario = await CrearEscenarioAsync();

        var respuesta = await GetAsync($"{Ruta}?{query}", escenario.TokenAdmin);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty(campo, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Sin_el_permiso_responde_403()
    {
        var escenario = await CrearEscenarioAsync();
        var token = TokensDePrueba.Emitir(new DatosAccessToken(escenario.Admin.Id, escenario.Admin.Email, escenario.EmpresaA.Id, escenario.SedeA.Id, [Roles.JefaturaIt]));

        var respuesta = await GetAsync(Ruta, token);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await respuesta.LeerCodigoAsync()).ShouldBe("ACCESO_DENEGADO");
    }

    [Fact]
    public async Task Un_registro_de_otra_empresa_no_aparece_y_su_detalle_responde_404()
    {
        var escenario = await CrearEscenarioAsync();
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var ajeno = Nuevo(empresaB.Id, Guid.CreateVersion7(), "2031-04-01T00:00:00Z");
        await InsertarAsync(ajeno);

        var pagina = await ListarAsync(escenario.TokenAdmin, $"entidadId={ajeno.EntidadId}");
        var detalle = await GetAsync($"{Ruta}/{ajeno.Id}", escenario.TokenAdmin);

        pagina.GetProperty("total").GetInt32().ShouldBe(0);
        detalle.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await detalle.LeerCodigoAsync()).ShouldBe("RECURSO_NO_ENCONTRADO");
    }

    [Fact]
    public async Task Los_eventos_sin_empresa_se_ven_segun_el_usuario()
    {
        var escenario = await CrearEscenarioAsync();
        var deLaEmpresa = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(deLaEmpresa, escenario.EmpresaA, Roles.Solicitante);
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var ajeno = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(ajeno, empresaB, Roles.AnalistaIt);
        var entidad = Guid.CreateVersion7();
        var eventoPropio = Nuevo(null, entidad, "2031-05-01T00:00:00Z", AccionesAuditoria.LoginFallido, usuarioId: deLaEmpresa.Id);
        var eventoAjeno = Nuevo(null, entidad, "2031-05-01T00:01:00Z", AccionesAuditoria.LoginFallido, usuarioId: ajeno.Id);
        var eventoSinUsuario = Nuevo(null, entidad, "2031-05-01T00:02:00Z", AccionesAuditoria.LoginFallido, datosDespues: """{"email": "nadie@prueba.pe"}""");
        await InsertarAsync(eventoPropio, eventoAjeno, eventoSinUsuario);

        var ids = Items(await ListarAsync(escenario.TokenAdmin, $"entidadId={entidad}"));

        ids.Select(item => item.GetProperty("id").GetGuid()).Order().ShouldBe(new[] { eventoPropio.Id, eventoSinUsuario.Id }.Order());
        ids.Single(item => item.GetProperty("id").GetGuid() == eventoSinUsuario.Id)
            .GetProperty("usuarioEmail").GetString().ShouldBe("nadie@prueba.pe");
        (await GetAsync($"{Ruta}/{eventoAjeno.Id}", escenario.TokenAdmin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task El_detalle_trae_los_datos_antes_y_despues()
    {
        var escenario = await CrearEscenarioAsync();
        var registro = Nuevo(escenario.EmpresaA.Id, Guid.CreateVersion7(), "2031-06-01T00:00:00Z", AccionesAuditoria.Actualizar, "location",
            usuarioId: escenario.Admin.Id, datosAntes: """{"nombre": "Planta 1"}""", datosDespues: """{"nombre": "Planta Norte"}""");
        await InsertarAsync(registro);

        var respuesta = await GetAsync($"{Ruta}/{registro.Id}", escenario.TokenAdmin);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var detalle = await respuesta.LeerJsonAsync();
        detalle.GetProperty("datosAntes").GetProperty("nombre").GetString().ShouldBe("Planta 1");
        detalle.GetProperty("datosDespues").GetProperty("nombre").GetString().ShouldBe("Planta Norte");
        detalle.GetProperty("usuarioEmail").GetString().ShouldBe(escenario.Admin.Email);
        detalle.GetProperty("ip").GetString().ShouldBe("10.0.0.5");
        detalle.GetProperty("origen").GetString().ShouldBe(OrigenesAuditoria.Web);
        detalle.GetProperty("fechaHora").GetDateTimeOffset().ShouldBe(Fecha("2031-06-01T00:00:00Z"));
    }

    [Fact]
    public async Task El_contrato_solo_ofrece_consultas_de_auditoria()
    {
        var documento = await _cliente.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative), Cancelacion);

        var rutas = JsonDocument.Parse(documento).RootElement.GetProperty("paths").EnumerateObject()
            .Where(ruta => ruta.Name.StartsWith(Ruta, StringComparison.Ordinal))
            .ToList();

        rutas.ShouldNotBeEmpty();
        rutas.SelectMany(ruta => ruta.Value.EnumerateObject().Select(operacion => operacion.Name))
            .Where(nombre => nombre is "get" or "post" or "put" or "patch" or "delete")
            .ShouldAllBe(metodo => metodo == "get");
    }

    private async Task<Escenario> CrearEscenarioAsync()
    {
        var empresaA = await _escenario.CrearEmpresaAsync("A");
        var sedeA = await _escenario.CrearSedeAsync(empresaA, "A1");
        var admin = await _escenario.CrearUsuarioAsync();
        await _escenario.AsignarRolAsync(admin, empresaA, Roles.AdminSistema, sedeA);
        var token = TokensDePrueba.Emitir(new DatosAccessToken(admin.Id, admin.Email, empresaA.Id, sedeA.Id, [Roles.AdminSistema]));
        return new Escenario(empresaA, sedeA, admin, token);
    }

    private static Registro Nuevo(
        Guid? empresaId,
        Guid entidadId,
        string fechaHora,
        string accion = AccionesAuditoria.Crear,
        string entidadTipo = "location",
        Guid? usuarioId = null,
        string? datosAntes = null,
        string? datosDespues = null) => new()
        {
            Id = Guid.CreateVersion7(),
            EmpresaId = empresaId,
            UsuarioId = usuarioId,
            Accion = accion,
            EntidadTipo = entidadTipo,
            EntidadId = entidadId,
            DatosAntes = datosAntes,
            DatosDespues = datosDespues ?? """{"codigo": "A1"}""",
            Ip = "10.0.0.5",
            Origen = OrigenesAuditoria.Web,
            FechaHora = Fecha(fechaHora),
        };

    private async Task InsertarAsync(params Registro[] registros)
    {
        await using var contexto = _escenario.NuevoContexto();
        contexto.Auditorias.AddRange(registros);
        await contexto.SaveChangesAsync(Cancelacion);
    }

    private async Task<JsonElement> ListarAsync(string token, string query)
    {
        var respuesta = await GetAsync($"{Ruta}?{query}", token);
        respuesta.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await respuesta.LeerJsonAsync();
    }

    private Task<HttpResponseMessage> GetAsync(string ruta, string token)
    {
        var peticion = new HttpRequestMessage(HttpMethod.Get, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _cliente.SendAsync(peticion, Cancelacion);
    }

    private static List<JsonElement> Items(JsonElement pagina) => [.. pagina.GetProperty("items").EnumerateArray()];

    private static DateTimeOffset Fecha(string texto) => DateTimeOffset.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);

    private static List<DateTimeOffset> Fechas(JsonElement pagina) =>
        Items(pagina).Select(item => item.GetProperty("fechaHora").GetDateTimeOffset()).ToList();

    private sealed record Escenario(Empresa EmpresaA, Location SedeA, Usuario Admin, string TokenAdmin);
}
