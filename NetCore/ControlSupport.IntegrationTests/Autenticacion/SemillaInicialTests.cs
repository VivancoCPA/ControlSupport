using System.Net;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using ControlSupport.Api.Infrastructure.Persistencia.Transversales;
using ControlSupport.IntegrationTests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.IntegrationTests.Autenticacion;

/// <summary>Spec autenticacion: semilla del primer arranque (design D12). Cada prueba usa su propia base vacía.</summary>
public sealed class SemillaInicialTests(BaseDatosFixture baseDatos)
{
    private const string EmailAdmin = "admin@deposito.pe";
    private const string ContrasenaAdmin = "AdminInicial2026";

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task En_una_base_sin_usuarios_crea_el_admin_y_puede_ingresar()
    {
        var cadena = await baseDatos.CrearBaseMigradaAsync();

        // En Development: también valida los ámbitos de la inyección de dependencias.
        using (var api = CrearApi(cadena, habilitada: true, entorno: "Development"))
        using (var cliente = api.CreateClient())
        {
            var login = await cliente.LoginAsync(EmailAdmin, ContrasenaAdmin);

            login.StatusCode.ShouldBe(HttpStatusCode.OK);
            var contexto = (await login.LeerJsonAsync()).GetProperty("contexto");
            contexto.GetProperty("empresaNombre").GetString().ShouldBe("Depósito");
            contexto.GetProperty("locationNombre").GetString().ShouldBe("Planta principal");
            contexto.GetProperty("roles").EnumerateArray().Select(rol => rol.GetString()).ShouldBe([Roles.AdminSistema]);
        }

        await using var baseNueva = BaseDatosFixture.CrearContexto(cadena);
        var rol = await baseNueva.UsuarioEmpresaRoles.SingleAsync(Cancelacion);
        rol.LocationDefaultId.ShouldNotBeNull();
        (await baseNueva.UsuarioPreferencias.CountAsync(Cancelacion)).ShouldBe(1);
    }

    [Fact]
    public async Task La_semilla_queda_auditada_con_origen_sistema()
    {
        var cadena = await baseDatos.CrearBaseMigradaAsync();
        using (var api = CrearApi(cadena, habilitada: true))
        {
            api.CreateClient().Dispose();
        }

        await using var baseNueva = BaseDatosFixture.CrearContexto(cadena);
        var registros = await baseNueva.Auditorias.AsNoTracking().ToListAsync(Cancelacion);
        registros.Select(registro => registro.EntidadTipo).Order()
            .ShouldBe(["empresa", "location", "usuario", "usuario_empresa_rol", "usuario_preferencia"]);
        registros.ShouldAllBe(registro => registro.Accion == AccionesAuditoria.Crear
            && registro.Origen == OrigenesAuditoria.Sistema && registro.UsuarioId == null && registro.Ip == null);
        registros.Single(registro => registro.EntidadTipo == "usuario").DatosDespues!.ShouldContain("\"password_hash\": \"***\"");
    }

    [Fact]
    public async Task Un_segundo_arranque_no_duplica_nada()
    {
        var cadena = await baseDatos.CrearBaseMigradaAsync();
        using (var primera = CrearApi(cadena, habilitada: true))
        {
            primera.CreateClient().Dispose();
        }

        using (var segunda = CrearApi(cadena, habilitada: true))
        {
            segunda.CreateClient().Dispose();
        }

        await using var baseNueva = BaseDatosFixture.CrearContexto(cadena);
        (await baseNueva.Empresas.CountAsync(Cancelacion)).ShouldBe(1);
        (await baseNueva.Locations.CountAsync(Cancelacion)).ShouldBe(1);
        (await baseNueva.Usuarios.CountAsync(Cancelacion)).ShouldBe(1);
    }

    [Fact]
    public async Task Deshabilitada_no_crea_nada()
    {
        var cadena = await baseDatos.CrearBaseMigradaAsync();

        using (var api = CrearApi(cadena, habilitada: false))
        {
            api.CreateClient().Dispose();
        }

        await using var baseNueva = BaseDatosFixture.CrearContexto(cadena);
        (await baseNueva.Usuarios.CountAsync(Cancelacion)).ShouldBe(0);
        (await baseNueva.Empresas.CountAsync(Cancelacion)).ShouldBe(0);
    }

    private ApiFactory CrearApi(string cadena, bool habilitada, string entorno = "Testing") => new(baseDatos, entorno, new Dictionary<string, string?>
    {
        ["ConnectionStrings:Default"] = cadena,
        ["Semilla:Habilitada"] = habilitada ? "true" : "false",
        ["Semilla:Empresa:Ruc"] = "20123456789",
        ["Semilla:Empresa:RazonSocial"] = "Depósito de Minerales S.A.",
        ["Semilla:Empresa:NombreCorto"] = "Depósito",
        ["Semilla:Sede:Codigo"] = "PLT",
        ["Semilla:Sede:Nombre"] = "Planta principal",
        ["Semilla:Sede:TipoSede"] = "PLANTA",
        ["Semilla:Admin:Email"] = EmailAdmin,
        ["Semilla:Admin:NombreCompleto"] = "Administrador del sistema",
        ["Semilla:Admin:Contrasena"] = ContrasenaAdmin,
    });
}
