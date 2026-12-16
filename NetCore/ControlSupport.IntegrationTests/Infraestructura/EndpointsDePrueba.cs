using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Endpoints;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Idempotencia;
using ControlSupport.Api.Common.Paginacion;
using ControlSupport.Api.Common.Seguridad;
using ControlSupport.Api.Common.Validacion;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>Endpoints que solo existen en las pruebas, para ejercitar los contratos transversales (design D8).</summary>
internal sealed class EndpointsDePrueba : IEndpointsAdicionales
{
    public const string MensajeSecreto = "Fallo interno con Host=db;Password=super-secreta";

    public void Mapear(RouteGroupBuilder v1)
    {
        // Contratos de la plataforma sin sesión (como en F0-1); los escenarios por usuario usan /pruebas-protegidas.
        var pruebas = v1.MapGroup("/pruebas").AllowAnonymous();
        MapearProtegidos(v1.MapGroup("/pruebas-protegidas"));

        pruebas.MapGet("/error", IResult () => throw new InvalidOperationException(MensajeSecreto));

        pruebas.MapPost("/validacion", (PruebaValidacionRequest request, ContadorEjecuciones contador) =>
            {
                contador.Incrementar();
                return TypedResults.Ok(request);
            })
            .ConValidacion<PruebaValidacionRequest>();

        pruebas.MapGet("/elementos", async (
            [AsParameters] PaginacionRequest request,
            PruebasDbContext baseDatos,
            IOptions<OpcionesPaginacion> opciones,
            CancellationToken cancellationToken) =>
        {
            var ordenamientos = new Ordenamientos<PruebaElemento>
            {
                ["id_asc"] = consulta => consulta.OrderBy(elemento => elemento.Id),
                ["nombre_desc"] = consulta => consulta.OrderByDescending(elemento => elemento.Nombre),
            };
            var validacion = new ValidadorPaginacion(opciones.Value, ordenamientos.Keys).Validate(request);
            if (!validacion.IsValid)
            {
                return Problemas.Validacion(validacion.ToDictionary());
            }

            return TypedResults.Ok(await baseDatos.Elementos.PaginarAsync(request, ordenamientos, opciones.Value, cancellationToken));
        });

        pruebas.MapPost("/operaciones", async (
                PruebaOperacionRequest request,
                ContadorEjecuciones contador,
                [FromQuery] int? demoraMs,
                [FromQuery] bool? fallar) =>
            {
                var ejecucion = contador.Incrementar();
                await Task.Delay(demoraMs ?? 0);
                return fallar == true
                    ? Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "Fallo de negocio simulado")
                    : TypedResults.Created($"/api/v1/pruebas/operaciones/{ejecucion}", new PruebaOperacionResponse(ejecucion, request.Valor));
            })
            .ConIdempotencia();
    }

    private static void MapearProtegidos(RouteGroupBuilder protegidos)
    {
        protegidos.MapGet("/yo", (UsuarioActual usuario) =>
            TypedResults.Ok(new PruebaUsuarioResponse(usuario.Id, usuario.Email, usuario.EmpresaId, usuario.LocationId, usuario.Roles)));

        protegidos.MapGet("/solo-admin", () => TypedResults.NoContent())
            .RequireAuthorization(ConfiguracionAutenticacion.PoliticaSoloAdminSistema);

        protegidos.MapPost("/operaciones", (PruebaOperacionRequest request, ContadorEjecuciones contador) =>
            {
                var ejecucion = contador.Incrementar();
                return TypedResults.Created($"/api/v1/pruebas-protegidas/operaciones/{ejecucion}", new PruebaOperacionResponse(ejecucion, request.Valor));
            })
            .ConIdempotencia();
    }
}

public sealed record PruebaUsuarioResponse(Guid Id, string Email, Guid EmpresaId, Guid LocationId, IReadOnlyList<string> Roles);

public sealed record PruebaValidacionRequest(string? Nombre, int Cantidad);

public sealed class PruebaValidacionValidator : AbstractValidator<PruebaValidacionRequest>
{
    public PruebaValidacionValidator()
    {
        RuleFor(request => request.Nombre).NotEmpty();
        RuleFor(request => request.Cantidad).GreaterThan(0);
    }
}

public sealed record PruebaOperacionRequest(string Valor);

public sealed record PruebaOperacionResponse(int Ejecucion, string Valor);

/// <summary>Cuenta cuántas veces se ejecutó realmente un endpoint de prueba.</summary>
public sealed class ContadorEjecuciones
{
    private int _total;

    public int Total => Volatile.Read(ref _total);

    public int Incrementar() => Interlocked.Increment(ref _total);
}
