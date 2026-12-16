using System.Security.Cryptography;
using System.Text;

namespace ControlSupport.Api.Common.Seguridad;

/// <summary>
/// Tokens opacos (refresh y recuperación): 256 bits aleatorios en base64url. En la base solo se guarda su
/// SHA-256: basta un hash rápido porque el valor no se puede adivinar por fuerza bruta (design D4).
/// </summary>
public static class TokensOpacos
{
    private const int BytesAleatorios = 32;

    public static string Generar() => Base64UrlSinRelleno(RandomNumberGenerator.GetBytes(BytesAleatorios));

    public static string Hash(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64UrlSinRelleno(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
