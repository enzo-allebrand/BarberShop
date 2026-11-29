using System.Security.Cryptography;
using System.Text;
using App.Common;
using Xunit;

namespace App.Tests.Common;

public class CriptografiaTests
{
    [Fact]
    public void GeraHash_DeveUsarSaltAleatorioComFormatoPbkdf2()
    {
        var hash1 = Criptografia.GeraHash("SenhaForte123");
        var hash2 = Criptografia.GeraHash("SenhaForte123");

        Assert.StartsWith("pbkdf2-sha256$", hash1);
        Assert.StartsWith("pbkdf2-sha256$", hash2);
        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void VerificarHash_DeveValidarSenhaCorretaSemPedirAtualizacao()
    {
        var hash = Criptografia.GeraHash("MinhaSenha@2026");

        var valido = Criptografia.VerificarHash("MinhaSenha@2026", hash, out var precisaAtualizar);

        Assert.True(valido);
        Assert.False(precisaAtualizar);
    }

    [Fact]
    public void VerificarHash_DeveRejeitarSenhaIncorreta()
    {
        var hash = Criptografia.GeraHash("MinhaSenha@2026");

        var valido = Criptografia.VerificarHash("SenhaErrada", hash, out var precisaAtualizar);

        Assert.False(valido);
        Assert.False(precisaAtualizar);
    }

    [Fact]
    public void VerificarHash_DeveValidarHashLegadoSha512ESolicitarMigracao()
    {
        const string senha = "SenhaLegada123";
        var sha512Legado = Convert.ToHexString(SHA512.HashData(Encoding.UTF8.GetBytes(senha))).ToLowerInvariant();

        var valido = Criptografia.VerificarHash(senha, sha512Legado, out var precisaAtualizar);

        Assert.True(valido);
        Assert.True(precisaAtualizar);
    }

    [Theory]
    [InlineData("", "pbkdf2-sha256$100000$abc$def")]
    [InlineData("senha", "")]
    [InlineData("senha", "pbkdf2-sha256$invalido$abc$def")]
    [InlineData("senha", "pbkdf2-sha256$100000$not-base64!$def")]
    public void VerificarHash_DeveRejeitarEntradasInvalidasOuCorrompidas(string senha, string hash)
    {
        var valido = Criptografia.VerificarHash(senha, hash, out _);

        Assert.False(valido);
    }
}
