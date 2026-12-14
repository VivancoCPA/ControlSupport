using System.Net;
using System.Text.Json;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.Plataforma;

public sealed class PaginacionTests(BaseDatosFixture baseDatos) : IDisposable
{
    private readonly ApiFactory _api = new(baseDatos);

    public void Dispose() => _api.Dispose();

    private Task<HttpResponseMessage> ListarAsync(string query) =>
        _api.CreateClient().GetAsync($"/api/v1/pruebas/elementos{query}", TestContext.Current.CancellationToken);

    private static int[] Ids(JsonElement pagina) =>
        pagina.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt32()).ToArray();

    [Fact]
    public async Task Sin_parametros_devuelve_la_primera_pagina_con_el_tamano_por_defecto()
    {
        var pagina = await (await ListarAsync("")).LeerJsonAsync();

        Ids(pagina).ShouldBe(Enumerable.Range(1, 20));
        pagina.GetProperty("total").GetInt32().ShouldBe(45);
        pagina.GetProperty("pagina").GetInt32().ShouldBe(1);
        pagina.GetProperty("tamano").GetInt32().ShouldBe(20);
    }

    [Fact]
    public async Task La_ultima_pagina_es_parcial()
    {
        var pagina = await (await ListarAsync("?pagina=3&tamano=20")).LeerJsonAsync();

        Ids(pagina).ShouldBe(Enumerable.Range(41, 5));
        pagina.GetProperty("total").GetInt32().ShouldBe(45);
    }

    [Fact]
    public async Task Una_pagina_fuera_de_rango_devuelve_items_vacio()
    {
        var pagina = await (await ListarAsync("?pagina=10&tamano=20")).LeerJsonAsync();

        Ids(pagina).ShouldBeEmpty();
        pagina.GetProperty("total").GetInt32().ShouldBe(45);
    }

    [Theory]
    [InlineData("?pagina=0", "pagina")]
    [InlineData("?tamano=101", "tamano")]
    [InlineData("?tamano=0", "tamano")]
    public async Task Parametros_invalidos_devuelven_400_en_el_campo(string query, string campo)
    {
        var respuesta = await ListarAsync(query);

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerCodigoAsync()).ShouldBe("VALIDACION_FALLIDA");
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty(campo, out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Un_orden_permitido_ordena()
    {
        var pagina = await (await ListarAsync("?orden=nombre_desc&tamano=3")).LeerJsonAsync();

        Ids(pagina).ShouldBe([45, 44, 43]);
    }

    [Fact]
    public async Task Un_orden_no_permitido_devuelve_400_y_los_datos_quedan_intactos()
    {
        var respuesta = await ListarAsync("?orden=" + Uri.EscapeDataString("nombre;DROP TABLE prueba_elemento"));

        respuesta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await respuesta.LeerJsonAsync()).GetProperty("errors").TryGetProperty("orden", out _).ShouldBeTrue();
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);
        var filas = await contexto.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM prueba_elemento")
            .SingleAsync(TestContext.Current.CancellationToken);
        filas.ShouldBe(PruebasDbContext.CantidadElementos);
    }
}
