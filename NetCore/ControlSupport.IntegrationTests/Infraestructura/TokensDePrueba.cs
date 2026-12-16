using ControlSupport.Api.Common.Configuracion;
using ControlSupport.Api.Common.Seguridad;
using Microsoft.Extensions.Options;

namespace ControlSupport.IntegrationTests.Infraestructura;

/// <summary>Emite access tokens como lo hace la API, pudiendo fecharlos en el pasado o firmarlos con otros datos.</summary>
public static class TokensDePrueba
{
    public static OpcionesJwt OpcionesPorDefecto(string? emisor = null, string? claveFirma = null) => new()
    {
        Emisor = emisor ?? "controlsupport-api",
        Audiencia = "controlsupport",
        ClaveFirma = claveFirma ?? ApiFactory.ClaveFirmaPruebas,
        MinutosAccessToken = 15,
        DiasRefreshToken = 7,
    };

    public static string Emitir(DatosAccessToken datos, TimeSpan? emitidoHace = null, OpcionesJwt? opciones = null)
    {
        var reloj = new RelojControlable();
        reloj.Retroceder(emitidoHace ?? TimeSpan.Zero);
        return new EmisorAccessToken(Options.Create(opciones ?? OpcionesPorDefecto()), reloj).Emitir(datos).Token;
    }

    public static DatosAccessToken Datos(params string[] roles) =>
        new(Guid.CreateVersion7(), "usuario@prueba.pe", Guid.CreateVersion7(), Guid.CreateVersion7(), roles);
}
