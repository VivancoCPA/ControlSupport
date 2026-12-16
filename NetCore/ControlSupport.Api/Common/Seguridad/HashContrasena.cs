using System.Security.Cryptography;
using System.Text;
using Isopoh.Cryptography.Argon2;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>
/// Hash de contraseñas con Argon2id en formato PHC ($argon2id$v=19$m=...,t=...,p=...$sal$hash), que guarda
/// sus parámetros: se pueden subir más adelante sin migrar datos (design D6). Parámetros según OWASP.
/// </summary>
public static class HashContrasena
{
    private const int MemoriaKib = 19 * 1024;
    private const int Iteraciones = 2;
    private const int Paralelismo = 1;
    private const int LongitudSal = 16;
    private const int LongitudHash = 32;

    // Hash de una contraseña aleatoria: verificar contra él tarda lo mismo que contra un usuario real, así
    // un correo inexistente no responde más rápido que una contraseña incorrecta.
    private static readonly Lazy<string> HashSenuelo = new(() => Calcular(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))));

    public static string Calcular(string contrasena)
    {
        var configuracion = new Argon2Config
        {
            Type = Argon2Type.HybridAddressing,
            Version = Argon2Version.Nineteen,
            TimeCost = Iteraciones,
            MemoryCost = MemoriaKib,
            Lanes = Paralelismo,
            Threads = Paralelismo,
            Password = Encoding.UTF8.GetBytes(contrasena),
            Salt = RandomNumberGenerator.GetBytes(LongitudSal),
            HashLength = LongitudHash,
        };
        return Argon2.Hash(configuracion);
    }

    public static bool Verificar(string hash, string contrasena) => Argon2.Verify(hash, contrasena);

    /// <summary>Gasta el mismo tiempo que una verificación real y siempre devuelve false.</summary>
    public static bool VerificarContraSenuelo(string contrasena)
    {
        _ = Argon2.Verify(HashSenuelo.Value, contrasena);
        return false;
    }
}
