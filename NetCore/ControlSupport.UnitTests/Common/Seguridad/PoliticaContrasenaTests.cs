using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Seguridad;
using FluentValidation;

namespace ControlSupport.UnitTests.Common.Seguridad;

public class PoliticaContrasenaTests
{
    private static readonly OpcionesPoliticaContrasena PoliticaPorDefecto = new()
    {
        LongitudMinima = 10,
        LongitudMaxima = 128,
        RequiereMayuscula = true,
        RequiereMinuscula = true,
        RequiereDigito = true,
    };

    [Theory]
    [InlineData("Abc12345", "al menos 10 caracteres")]
    [InlineData("ClaveSinNumeros", "un dígito")]
    [InlineData("clave12345a", "mayúscula")]
    [InlineData("CLAVE12345A", "minúscula")]
    [InlineData("", "obligatoria")]
    public void Rechaza_la_contrasena_que_incumple_una_regla(string contrasena, string fragmentoMensaje)
    {
        var resultado = new Validador(PoliticaPorDefecto).Validate(new Peticion(contrasena));

        resultado.IsValid.ShouldBeFalse();
        resultado.Errors.ShouldAllBe(error => error.PropertyName == nameof(Peticion.Contrasena));
        resultado.Errors.ShouldContain(error => error.ErrorMessage.Contains(fragmentoMensaje, StringComparison.Ordinal));
    }

    [Fact]
    public void Rechaza_la_contrasena_mas_larga_que_el_maximo()
    {
        var contrasena = "Aa1" + new string('x', 126);

        var resultado = new Validador(PoliticaPorDefecto).Validate(new Peticion(contrasena));

        resultado.Errors.ShouldContain(error => error.ErrorMessage.Contains("como máximo 128", StringComparison.Ordinal));
    }

    [Fact]
    public void Acepta_una_contrasena_que_cumple_la_politica()
    {
        new Validador(PoliticaPorDefecto).Validate(new Peticion("ClaveSegura2026")).IsValid.ShouldBeTrue();
    }

    [Fact]
    public void No_exige_las_clases_de_caracteres_desactivadas()
    {
        var politica = new OpcionesPoliticaContrasena { LongitudMinima = 4, LongitudMaxima = 20 };

        new Validador(politica).Validate(new Peticion("solominusculas")).IsValid.ShouldBeTrue();
    }

    private sealed record Peticion(string? Contrasena);

    private sealed class Validador : AbstractValidator<Peticion>
    {
        public Validador(OpcionesPoliticaContrasena politica) =>
            RuleFor(peticion => peticion.Contrasena).CumplePolitica(politica);
    }
}
