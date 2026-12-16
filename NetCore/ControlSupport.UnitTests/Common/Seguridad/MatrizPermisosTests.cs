using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;

namespace ControlSupport.UnitTests.Common.Seguridad;

/// <summary>La matriz del código debe ser la de SRS §3.2 (sin Aprobador Gerencial) más los permisos de F0-3/F0-4.</summary>
public class MatrizPermisosTests
{
    private const string A = Roles.AdminSistema;
    private const string J = Roles.JefaturaIt;
    private const string An = Roles.AnalistaIt;
    private const string S = Roles.Solicitante;

    // Transcripción independiente de SRS §3.2, fila por fila (design D1).
    private static readonly Dictionary<string, string[]> MatrizEsperada = new()
    {
        ["ORGANIZACION_GESTIONAR"] = [A],
        ["ORGANIZACION_LEER"] = [A, J, An],
        ["USUARIOS_GESTIONAR"] = [A],
        ["USUARIOS_LEER"] = [A, J],
        ["COLABORADORES_EDITAR"] = [A, J, An],
        ["COLABORADORES_INACTIVAR"] = [A, J],
        ["PARAMETROS_GESTIONAR"] = [A, J],
        ["PARAMETROS_LEER"] = [A, J, An],
        ["CATALOGO_GESTIONAR"] = [A, J, An],
        ["CATALOGO_LEER"] = [A, J, An, S],
        ["STOCK_MOVER"] = [A, J, An],
        ["AJUSTES_EJECUTAR"] = [A, J, An],
        ["AJUSTES_APROBAR"] = [A, J],
        ["TOMA_PLANIFICAR_APROBAR"] = [A, J],
        ["TOMA_CONTAR_CONCILIAR"] = [A, An],
        ["ETIQUETAS_GESTIONAR"] = [A, J, An],
        ["SOLICITUDES_CREAR"] = [A, J, An, S],
        ["SOLICITUDES_CREAR_A_NOMBRE_DE"] = [A, J, An],
        ["SOLICITUDES_VER_EMPRESA"] = [A, J, An],
        ["SOLICITUDES_APROBAR"] = [A, J],
        ["ENTREGAS_REGISTRAR"] = [A, J, An],
        ["DEVOLUCIONES_REGISTRAR"] = [A, J, An],
        ["INCIDENCIAS_GESTIONAR"] = [A, J, An],
        ["INCIDENCIAS_APROBAR_CIERRE"] = [A, J],
        ["REPARACIONES_GESTIONAR"] = [A, J, An],
        ["BAJAS_PROPONER"] = [A, An],
        ["BAJAS_APROBAR"] = [A, J],
        ["REPORTES_TODOS"] = [A, J],
        ["REPORTES_OPERATIVOS"] = [A, J, An],
        ["REPORTES_HISTORIAL_PROPIO"] = [A, J, An, S],
        ["ALERTAS_GESTIONAR"] = [A, J],
        ["ALERTAS_LEER"] = [A, J, An],
        ["AUDITORIA_LEER"] = [A],
        ["SESIONES_REVOCAR"] = [A],
    };

    [Fact]
    public void La_matriz_coincide_permiso_por_permiso_con_el_SRS()
    {
        MatrizPermisos.RolesPorPermiso.Keys.Order().ShouldBe(MatrizEsperada.Keys.Order());
        foreach (var (permiso, roles) in MatrizEsperada)
        {
            MatrizPermisos.RolesPorPermiso[permiso].Order().ShouldBe(roles.Order(), $"Roles de {permiso}");
        }
    }

    [Fact]
    public void Solo_Soporte_gestiona_incidencias()
    {
        MatrizPermisos.RolesPorPermiso[Permisos.IncidenciasGestionar].Order().ShouldBe(new[] { A, J, An }.Order());
    }

    [Fact]
    public void El_Aprobador_Gerencial_no_tiene_permisos()
    {
        MatrizPermisos.PermisosDe([Roles.AprobadorGerencial]).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(Permisos.AuditoriaLeer)]
    [InlineData(Permisos.SesionesRevocar)]
    public void Auditoria_y_revocacion_solo_para_el_Admin(string permiso)
    {
        MatrizPermisos.RolesPorPermiso[permiso].ShouldBe([A]);
    }

    [Fact]
    public void Los_permisos_de_varios_roles_son_la_union_sin_repetidos()
    {
        var permisos = MatrizPermisos.PermisosDe([An, J]);

        permisos.ShouldBeUnique();
        permisos.ShouldContain(Permisos.AjustesAprobar);
        permisos.ShouldContain(Permisos.TomaContarConciliar);
        permisos.ShouldContain(Permisos.TomaPlanificarAprobar);
        permisos.ShouldNotContain(Permisos.AuditoriaLeer);
        permisos.Count.ShouldBe(MatrizEsperada.Count(fila => fila.Value.Contains(An) || fila.Value.Contains(J)));
    }
}
