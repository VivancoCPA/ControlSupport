using ControlSupport.Api.Common.Configuracion;
using FluentValidation;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>
/// Reglas de la política de contraseña configurable (RF-SEG-02; design D8): una regla por condición, cada
/// una con su mensaje. "Distinta del correo" la valida quien conoce al usuario.
/// </summary>
public static class PoliticaContrasena
{
    public static IRuleBuilderOptions<T, string?> CumplePolitica<T>(
        this IRuleBuilder<T, string?> regla, OpcionesPoliticaContrasena politica)
    {
        var opciones = regla
            .NotEmpty().WithMessage("La contraseña es obligatoria.")
            .MinimumLength(politica.LongitudMinima).WithMessage($"Debe tener al menos {politica.LongitudMinima} caracteres.")
            .MaximumLength(politica.LongitudMaxima).WithMessage($"Debe tener como máximo {politica.LongitudMaxima} caracteres.");
        if (politica.RequiereMayuscula)
        {
            opciones = opciones.Must(clave => clave is not null && clave.Any(char.IsUpper))
                .WithMessage("Debe tener al menos una letra mayúscula.");
        }

        if (politica.RequiereMinuscula)
        {
            opciones = opciones.Must(clave => clave is not null && clave.Any(char.IsLower))
                .WithMessage("Debe tener al menos una letra minúscula.");
        }

        if (politica.RequiereDigito)
        {
            opciones = opciones.Must(clave => clave is not null && clave.Any(char.IsAsciiDigit))
                .WithMessage("Debe tener al menos un dígito.");
        }

        return opciones;
    }
}
