using ControlSupport.Api.Common.Configuracion;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace ControlSupport.Api.Common.Paginacion;

/// <summary>Parámetros de query de un listado: ?pagina=1&amp;tamano=20&amp;orden=fecha_desc.</summary>
public sealed record PaginacionRequest(int? Pagina, int? Tamano, string? Orden);

/// <summary>Respuesta de un listado. Total es la cantidad de elementos de todas las páginas.</summary>
public sealed record PaginaResponse<T>(IReadOnlyList<T> Items, int Total, int Pagina, int Tamano);

/// <summary>
/// Lista blanca de ordenamientos de un endpoint: clave pública (por ejemplo "fecha_desc") → cómo ordenar.
/// El primero es el orden por defecto. El texto recibido solo se usa para buscar en esta lista.
/// </summary>
public sealed class Ordenamientos<T> : OrderedDictionary<string, Func<IQueryable<T>, IOrderedQueryable<T>>>
{
    public Ordenamientos() : base(StringComparer.Ordinal) { }
}

public sealed class ValidadorPaginacion : AbstractValidator<PaginacionRequest>
{
    public ValidadorPaginacion(OpcionesPaginacion opciones, IEnumerable<string> ordenesPermitidos)
    {
        var permitidos = ordenesPermitidos.ToHashSet(StringComparer.Ordinal);

        RuleFor(request => request.Pagina)
            .GreaterThanOrEqualTo(1)
            .LessThanOrEqualTo(int.MaxValue / opciones.TamanoMaximo);
        RuleFor(request => request.Tamano)
            .InclusiveBetween(1, opciones.TamanoMaximo);
        RuleFor(request => request.Orden)
            .Must(orden => orden is null || permitidos.Contains(orden))
            .WithMessage($"Valor de orden no permitido. Valores válidos: {string.Join(", ", permitidos)}.");
    }
}

public static class PaginacionExtensiones
{
    /// <summary>Aplica el orden de la lista blanca, Skip/Take y el conteo total. Requiere una request ya validada.</summary>
    public static async Task<PaginaResponse<T>> PaginarAsync<T>(
        this IQueryable<T> consulta,
        PaginacionRequest request,
        Ordenamientos<T> ordenamientos,
        OpcionesPaginacion opciones,
        CancellationToken cancellationToken)
    {
        var pagina = request.Pagina ?? 1;
        var tamano = request.Tamano ?? opciones.TamanoPorDefecto;
        var ordenar = request.Orden is null ? ordenamientos.GetAt(0).Value : ordenamientos[request.Orden];

        var total = await consulta.CountAsync(cancellationToken);
        var items = await ordenar(consulta)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync(cancellationToken);

        return new PaginaResponse<T>(items, total, pagina, tamano);
    }
}
