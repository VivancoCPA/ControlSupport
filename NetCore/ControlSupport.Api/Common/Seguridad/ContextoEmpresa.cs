namespace ControlSupport.Api.Common.Seguridad;

/// <summary>
/// Empresa de la petición en curso para el aislamiento por empresa (SRS §2.1; design D3). Sale solo del claim
/// empresa_id del access token: sin sesión no hay empresa y el filtro global no deja ver ningún dato de empresa.
/// Los procesos de confianza sin usuario (semilla, jobs) lo declaran con <see cref="EjecutarComoSistema"/>.
/// </summary>
public sealed class ContextoEmpresa(IHttpContextAccessor? accesoContexto)
{
    /// <summary>Empresa del contexto activo, o null si la petición es anónima o no hay petición.</summary>
    public Guid? EmpresaId
    {
        get
        {
            var usuario = accesoContexto?.HttpContext?.User;
            var valor = usuario?.Identity?.IsAuthenticated == true ? usuario.FindFirst(ClaimsSesion.EmpresaId)?.Value : null;
            return Guid.TryParse(valor, out var empresaId) ? empresaId : null;
        }
    }

    /// <summary>Proceso del sistema: ve y escribe datos de todas las empresas. Nunca se activa en una petición HTTP.</summary>
    public bool EsSistema { get; private set; }

    public void EjecutarComoSistema() => EsSistema = true;

    /// <summary>Contexto para procesos fuera de DI (herramientas de EF y pruebas de base de datos).</summary>
    public static ContextoEmpresa ParaSistema()
    {
        var contexto = new ContextoEmpresa(null);
        contexto.EjecutarComoSistema();
        return contexto;
    }

    /// <summary>Si la empresa nombrada en la ruta o el cuerpo es la del contexto activo (si no: 403, design D4).</summary>
    public bool EsEmpresaActiva(Guid empresaId) => EmpresaId == empresaId;
}

/// <summary>Entidad que pertenece a una empresa: recibe el filtro global por empresa (design D3).</summary>
public interface IPerteneceEmpresa
{
    Guid EmpresaId { get; }
}

/// <summary>Entidad con fecha y usuario de creación y de última modificación, que completa la auditoría (design D5).</summary>
public interface IConCamposAuditoria
{
    DateTimeOffset CreadoEn { get; set; }
    Guid? CreadoPor { get; set; }
    DateTimeOffset? ActualizadoEn { get; set; }
    Guid? ActualizadoPor { get; set; }
}
