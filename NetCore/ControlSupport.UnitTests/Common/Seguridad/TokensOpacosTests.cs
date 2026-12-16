using System.Text.RegularExpressions;
using ControlSupport.Api.Common.Seguridad;

namespace ControlSupport.UnitTests.Common.Seguridad;

public partial class TokensOpacosTests
{
    [Fact]
    public void Genera_256_bits_en_base64url_sin_relleno()
    {
        var token = TokensOpacos.Generar();

        token.Length.ShouldBe(43);
        Base64Url().IsMatch(token).ShouldBeTrue();
        TokensOpacos.Generar().ShouldNotBe(token);
    }

    [Fact]
    public void El_hash_es_sha256_hexadecimal_y_determinista()
    {
        var hash = TokensOpacos.Hash("token-de-prueba");

        hash.Length.ShouldBe(64);
        HexMinusculas().IsMatch(hash).ShouldBeTrue();
        TokensOpacos.Hash("token-de-prueba").ShouldBe(hash);
        TokensOpacos.Hash("otro-token").ShouldNotBe(hash);
    }

    [GeneratedRegex("^[A-Za-z0-9_-]+$")]
    private static partial Regex Base64Url();

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex HexMinusculas();
}
