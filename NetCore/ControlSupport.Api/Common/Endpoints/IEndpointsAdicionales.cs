namespace ControlSupport.Api.Common.Endpoints;

/// <summary>
/// Endpoints que se mapean además de las features, dentro del grupo /api/v1 (design D8). En producción no
/// hay ninguno registrado; las pruebas de integración registran endpoints de prueba para los contratos
/// transversales (paginación, idempotencia, errores).
/// </summary>
public interface IEndpointsAdicionales
{
    void Mapear(RouteGroupBuilder v1);
}
