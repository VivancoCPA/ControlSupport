using ControlSupport.Api.Infrastructure.Persistencia.Identidad;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>
/// Nombres de los permisos (design D1). Son parte del contrato: viajan al cliente en la sesión y el perfil,
/// y cada uno es también el nombre de su política de autorización. No se renombran.
/// </summary>
public static class Permisos
{
    public const string OrganizacionGestionar = "ORGANIZACION_GESTIONAR";
    public const string OrganizacionLeer = "ORGANIZACION_LEER";
    public const string UsuariosGestionar = "USUARIOS_GESTIONAR";
    public const string UsuariosLeer = "USUARIOS_LEER";
    public const string ColaboradoresEditar = "COLABORADORES_EDITAR";
    public const string ColaboradoresInactivar = "COLABORADORES_INACTIVAR";
    public const string ParametrosGestionar = "PARAMETROS_GESTIONAR";
    public const string ParametrosLeer = "PARAMETROS_LEER";
    public const string CatalogoGestionar = "CATALOGO_GESTIONAR";
    public const string CatalogoLeer = "CATALOGO_LEER";
    public const string StockMover = "STOCK_MOVER";
    public const string AjustesEjecutar = "AJUSTES_EJECUTAR";
    public const string AjustesAprobar = "AJUSTES_APROBAR";
    public const string TomaPlanificarAprobar = "TOMA_PLANIFICAR_APROBAR";
    public const string TomaContarConciliar = "TOMA_CONTAR_CONCILIAR";
    public const string EtiquetasGestionar = "ETIQUETAS_GESTIONAR";
    public const string SolicitudesCrear = "SOLICITUDES_CREAR";
    public const string SolicitudesCrearANombreDe = "SOLICITUDES_CREAR_A_NOMBRE_DE";
    public const string SolicitudesVerEmpresa = "SOLICITUDES_VER_EMPRESA";
    public const string SolicitudesAprobar = "SOLICITUDES_APROBAR";
    public const string EntregasRegistrar = "ENTREGAS_REGISTRAR";
    public const string DevolucionesRegistrar = "DEVOLUCIONES_REGISTRAR";
    public const string IncidenciasGestionar = "INCIDENCIAS_GESTIONAR";
    public const string IncidenciasAprobarCierre = "INCIDENCIAS_APROBAR_CIERRE";
    public const string ReparacionesGestionar = "REPARACIONES_GESTIONAR";
    public const string BajasProponer = "BAJAS_PROPONER";
    public const string BajasAprobar = "BAJAS_APROBAR";
    public const string ReportesTodos = "REPORTES_TODOS";
    public const string ReportesOperativos = "REPORTES_OPERATIVOS";
    public const string ReportesHistorialPropio = "REPORTES_HISTORIAL_PROPIO";
    public const string AlertasGestionar = "ALERTAS_GESTIONAR";
    public const string AlertasLeer = "ALERTAS_LEER";
    public const string AuditoriaLeer = "AUDITORIA_LEER";
    public const string SesionesRevocar = "SESIONES_REVOCAR";
}

/// <summary>
/// Matriz RBAC de SRS §3.2 sin el Aprobador Gerencial, que no tiene permisos hasta F3-2 (design D1).
/// Las reglas que dependen de los datos ("solo las propias", "bajo umbral") las aplica cada módulo.
/// </summary>
public static class MatrizPermisos
{
    private const string A = Roles.AdminSistema;
    private const string J = Roles.JefaturaIt;
    private const string An = Roles.AnalistaIt;
    private const string S = Roles.Solicitante;

    public static readonly IReadOnlyDictionary<string, string[]> RolesPorPermiso = new Dictionary<string, string[]>
    {
        // Empresas, localidades y vínculos: Admin total; Jefatura y Analista lectura.
        [Permisos.OrganizacionGestionar] = [A],
        [Permisos.OrganizacionLeer] = [A, J, An],
        // Usuarios, roles, áreas y centros de costo: Admin total; Jefatura lectura.
        [Permisos.UsuariosGestionar] = [A],
        [Permisos.UsuariosLeer] = [A, J],
        // Colaboradores: Admin y Jefatura total; Analista crear/editar.
        [Permisos.ColaboradoresEditar] = [A, J, An],
        [Permisos.ColaboradoresInactivar] = [A, J],
        // Parámetros del sistema: Admin y Jefatura total; Analista lectura.
        [Permisos.ParametrosGestionar] = [A, J],
        [Permisos.ParametrosLeer] = [A, J, An],
        // Catálogo: Soporte total; Solicitante lectura (solo activos: regla de F1-1).
        [Permisos.CatalogoGestionar] = [A, J, An],
        [Permisos.CatalogoLeer] = [A, J, An, S],
        // Ingresos de stock y traslados.
        [Permisos.StockMover] = [A, J, An],
        // Ajustes: Analista ejecuta (bajo umbral: regla de F1-5); Jefatura aprueba y ejecuta.
        [Permisos.AjustesEjecutar] = [A, J, An],
        [Permisos.AjustesAprobar] = [A, J],
        // Toma de inventario: Jefatura planifica y aprueba; Analista cuenta y concilia.
        [Permisos.TomaPlanificarAprobar] = [A, J],
        [Permisos.TomaContarConciliar] = [A, An],
        // Etiquetas.
        [Permisos.EtiquetasGestionar] = [A, J, An],
        // Solicitudes: todos crean (el Solicitante, las propias); Soporte también "a nombre de".
        [Permisos.SolicitudesCrear] = [A, J, An, S],
        [Permisos.SolicitudesCrearANombreDe] = [A, J, An],
        // Ver solicitudes: Soporte las de la empresa; el Solicitante las propias (regla de F2-1).
        [Permisos.SolicitudesVerEmpresa] = [A, J, An],
        // Aprobar solicitudes críticas o entre empresas.
        [Permisos.SolicitudesAprobar] = [A, J],
        // Entregar, registrar préstamos y asignaciones.
        [Permisos.EntregasRegistrar] = [A, J, An],
        // Devoluciones y prórrogas.
        [Permisos.DevolucionesRegistrar] = [A, J, An],
        // Registrar y gestionar incidencias: solo Soporte (RF-SEG-04).
        [Permisos.IncidenciasGestionar] = [A, J, An],
        // Aprobar cierre de incidencias.
        [Permisos.IncidenciasAprobarCierre] = [A, J],
        // Reparaciones.
        [Permisos.ReparacionesGestionar] = [A, J, An],
        // Bajas: Analista propone; Jefatura aprueba.
        [Permisos.BajasProponer] = [A, An],
        [Permisos.BajasAprobar] = [A, J],
        // Reportes: Admin y Jefatura todos; Analista operativos; Solicitante su historial.
        [Permisos.ReportesTodos] = [A, J],
        [Permisos.ReportesOperativos] = [A, J, An],
        [Permisos.ReportesHistorialPropio] = [A, J, An, S],
        // Alertas y reportes programados: Admin y Jefatura total; Analista lectura.
        [Permisos.AlertasGestionar] = [A, J],
        [Permisos.AlertasLeer] = [A, J, An],
        // Auditoría (agregada en F0-4) y revocación de sesiones (F0-3): solo Admin.
        [Permisos.AuditoriaLeer] = [A],
        [Permisos.SesionesRevocar] = [A],
    };

    /// <summary>Unión de los permisos de los roles dados, sin repetidos y en el orden de la matriz.</summary>
    public static IReadOnlyList<string> PermisosDe(IEnumerable<string> roles)
    {
        var conjuntoRoles = roles.ToHashSet(StringComparer.Ordinal);
        return RolesPorPermiso
            .Where(permiso => permiso.Value.Any(conjuntoRoles.Contains))
            .Select(permiso => permiso.Key)
            .ToList();
    }
}
