using ControlSupport.Api.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>A quién pertenece un registro referenciado por id en la ruta o el cuerpo de una petición.</summary>
public enum ResultadoReferencia
{
    Propia,
    OtraEmpresa,
    NoExiste,
}

/// <summary>
/// Ayudas para el 403 explícito (design D4). Un recurso pedido por su id responde 404 gracias al filtro global;
/// un registro de otra empresa nombrado en la petición (por ejemplo, la sede de un movimiento) responde 403.
/// Uso en un handler:
/// <code>
/// switch (await baseDatos.Locations.ResolverReferenciaAsync(request.LocationId, contexto, ct))
/// {
///     case ResultadoReferencia.OtraEmpresa: return Problemas.Error(403, CodigosError.AccesoDenegado, ...);
///     case ResultadoReferencia.NoExiste: return Problemas.Error(404, CodigosError.RecursoNoEncontrado, ...);
/// }
/// </code>
/// </summary>
public static class AccesoEmpresa
{
    public static async Task<ResultadoReferencia> ResolverReferenciaAsync<TEntidad>(
        this DbSet<TEntidad> conjunto, Guid id, ContextoEmpresa contexto, CancellationToken cancellationToken)
        where TEntidad : class, IPerteneceEmpresa
    {
        // Excepción explícita al filtro: solo se lee la empresa del registro para distinguir 403 de 404.
        var empresaId = await conjunto
            .IgnoreQueryFilters([FiltrosConsulta.Empresa])
            .Where(entidad => EF.Property<Guid>(entidad, "Id") == id)
            .Select(entidad => (Guid?)entidad.EmpresaId)
            .SingleOrDefaultAsync(cancellationToken);

        if (empresaId is null)
        {
            return ResultadoReferencia.NoExiste;
        }

        return contexto.EsSistema || contexto.EsEmpresaActiva(empresaId.Value)
            ? ResultadoReferencia.Propia
            : ResultadoReferencia.OtraEmpresa;
    }
}
