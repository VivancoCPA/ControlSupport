using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.ControlAcceso;

/// <summary>Filtro global por empresa que falla cerrado (design D3).</summary>
public class FiltroEmpresaTests(BaseDatosFixture baseDatos)
{
    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;
    private readonly EscenarioIdentidad _escenario = new(baseDatos);

    // Tablas de identidad que cruzan empresas por naturaleza, y la auditoría con su regla propia (design D3, D9).
    private static readonly HashSet<Type> ExcepcionesConEmpresaId = [typeof(UsuarioEmpresaRol), typeof(RefreshToken), typeof(Auditoria)];

    [Fact]
    public async Task Con_contexto_solo_se_ven_las_sedes_de_la_empresa()
    {
        var (empresaA, sedesA, sedesB) = await CrearDosEmpresasAsync();
        await using var contexto = ContextosDePrueba.ConEmpresa(baseDatos.CadenaApp, empresaA);

        var visibles = await contexto.Locations.Where(sede => sedesA.Contains(sede.Id) || sedesB.Contains(sede.Id))
            .Select(sede => sede.Id).ToListAsync(Cancelacion);

        visibles.Order().ShouldBe(sedesA.Order());
    }

    [Fact]
    public async Task Sin_contexto_no_se_ve_ninguna_sede()
    {
        var (_, sedesA, sedesB) = await CrearDosEmpresasAsync();
        await using var contexto = ContextosDePrueba.SinEmpresa(baseDatos.CadenaApp);

        var visibles = await contexto.Locations.CountAsync(sede => sedesA.Contains(sede.Id) || sedesB.Contains(sede.Id), Cancelacion);

        visibles.ShouldBe(0);
    }

    [Fact]
    public async Task En_modo_sistema_se_ven_todas()
    {
        var (_, sedesA, sedesB) = await CrearDosEmpresasAsync();
        await using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);

        var visibles = await contexto.Locations.CountAsync(sede => sedesA.Contains(sede.Id) || sedesB.Contains(sede.Id), Cancelacion);

        visibles.ShouldBe(sedesA.Count + sedesB.Count);
    }

    [Fact]
    public void Toda_entidad_con_empresa_tiene_el_filtro()
    {
        using var contexto = BaseDatosFixture.CrearContexto(baseDatos.CadenaApp);

        foreach (var entidad in contexto.Model.GetEntityTypes())
        {
            var tieneEmpresaId = entidad.FindProperty(nameof(IPerteneceEmpresa.EmpresaId)) is not null;
            if (!tieneEmpresaId || ExcepcionesConEmpresaId.Contains(entidad.ClrType))
            {
                continue;
            }

            typeof(IPerteneceEmpresa).IsAssignableFrom(entidad.ClrType)
                .ShouldBeTrue($"{entidad.ClrType.Name} tiene EmpresaId: debe implementar IPerteneceEmpresa o justificar la excepción.");
            entidad.FindDeclaredQueryFilter(FiltrosConsulta.Empresa)
                .ShouldNotBeNull($"{entidad.ClrType.Name} no tiene el filtro {FiltrosConsulta.Empresa}.");
        }
    }

    private async Task<(Guid EmpresaA, List<Guid> SedesA, List<Guid> SedesB)> CrearDosEmpresasAsync()
    {
        var empresaA = await _escenario.CrearEmpresaAsync("A");
        var empresaB = await _escenario.CrearEmpresaAsync("B");
        var sedesA = new List<Guid>
        {
            (await _escenario.CrearSedeAsync(empresaA, "A1")).Id,
            (await _escenario.CrearSedeAsync(empresaA, "A2")).Id,
        };
        var sedesB = new List<Guid> { (await _escenario.CrearSedeAsync(empresaB, "B1")).Id };
        return (empresaA.Id, sedesA, sedesB);
    }
}
