using ControlSupport.Api.Common.Seguridad;

namespace ControlSupport.UnitTests.Common.Seguridad;

public class HashContrasenaTests
{
    [Fact]
    public void Calcula_un_hash_argon2id_que_verifica_solo_la_contrasena_correcta()
    {
        var hash = HashContrasena.Calcular("ClaveSegura2026");

        hash.ShouldStartWith("$argon2id$");
        HashContrasena.Verificar(hash, "ClaveSegura2026").ShouldBeTrue();
        HashContrasena.Verificar(hash, "ClaveSegura2027").ShouldBeFalse();
    }

    [Fact]
    public void Dos_hashes_de_la_misma_contrasena_son_distintos()
    {
        HashContrasena.Calcular("ClaveSegura2026").ShouldNotBe(HashContrasena.Calcular("ClaveSegura2026"));
    }

    [Fact]
    public void Verificar_contra_el_senuelo_siempre_es_falso()
    {
        HashContrasena.VerificarContraSenuelo("ClaveSegura2026").ShouldBeFalse();
    }
}
