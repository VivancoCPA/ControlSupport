using ControlSupport.Api.Common.Idempotencia;
using ControlSupport.Api.Infrastructure.Persistencia.Identidad;
using Registro = ControlSupport.Api.Infrastructure.Persistencia.Transversales.Auditoria;

namespace ControlSupport.Api.Common.Auditoria;

/// <summary>Qué se audita automáticamente y cómo se protegen los campos (design D5). Todo en un solo lugar.</summary>
public static class ReglasAuditoria
{
    /// <summary>Marcador que reemplaza el valor de un campo sensible: solo indica que cambió.</summary>
    public const string ValorSensible = "***";

    /// <summary>Datos técnicos: sesiones, tokens, idempotencia y la propia auditoría.</summary>
    public static readonly HashSet<Type> EntidadesNoAuditadas =
    [
        typeof(RegistroIdempotencia), typeof(RefreshToken), typeof(TokenRecuperacion), typeof(Registro),
    ];

    /// <summary>
    /// Columnas que no se registran: los campos de auditoría (ya están en el registro) y los técnicos del inicio
    /// de sesión, que se registran como eventos de seguridad.
    /// </summary>
    public static readonly HashSet<string> CamposIgnorados =
    [
        "creado_en", "creado_por", "actualizado_en", "actualizado_por", "version",
        "ultimo_acceso", "intentos_fallidos", "bloqueado_hasta",
    ];

    /// <summary>Contraseñas, hashes y secretos: nunca se guardan en claro.</summary>
    public static bool EsCampoSensible(string columna) =>
        columna.EndsWith("_hash", StringComparison.Ordinal) || columna.Contains("contrasena", StringComparison.Ordinal);
}
