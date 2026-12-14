using System.Text.Json;
using ControlSupport.Api.Common.Errores;
using ControlSupport.Api.Common.Paginacion;
using FluentValidation;

namespace ControlSupport.Api.Common.Validacion;

internal static class Validacion
{
    public static IServiceCollection AddValidacion(this IServiceCollection services)
    {
        // Los errores se reportan con el nombre del campo tal como viaja en JSON (camelCase).
        ValidatorOptions.Global.PropertyNameResolver = (_, miembro, _) =>
            miembro is null ? null : JsonNamingPolicy.CamelCase.ConvertName(miembro.Name);
        // ValidadorPaginacion se crea en cada endpoint con su lista blanca de orden: no se registra en DI.
        return services.AddValidatorsFromAssemblyContaining<Program>(
            filter: resultado => resultado.ValidatorType != typeof(ValidadorPaginacion),
            includeInternalTypes: true);
    }

    /// <summary>Valida el argumento TRequest del endpoint antes de ejecutarlo (design D5).</summary>
    public static RouteHandlerBuilder ConValidacion<TRequest>(this RouteHandlerBuilder endpoint) =>
        endpoint
            .AddEndpointFilter<FiltroValidacion<TRequest>>()
            .ProducesValidationProblem();
}

internal sealed class FiltroValidacion<TRequest>(IValidator<TRequest> validador) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate siguiente)
    {
        var argumento = contexto.Arguments.OfType<TRequest>().FirstOrDefault();
        if (argumento is null)
        {
            return Problemas.Validacion(new Dictionary<string, string[]> { [""] = ["La petición no tiene cuerpo."] });
        }

        var resultado = await validador.ValidateAsync(argumento, contexto.HttpContext.RequestAborted);
        return resultado.IsValid ? await siguiente(contexto) : Problemas.Validacion(resultado.ToDictionary());
    }
}
