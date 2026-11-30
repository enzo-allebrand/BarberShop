using System.Text.Json;
using App.Common;
using Xunit;

namespace App.Tests.Common;

public class JsonLogTests
{
    private class DtoComDadoSensivel
    {
        public string Nome { get; set; } = "Alice";

        [NaoLogar]
        public string Cpf { get; set; } = "123.456.789-00";
    }

    [Fact]
    public void Serializar_DeveMascararCamposSigilososPeloNome()
    {
        var json = JsonLog.Serializar(new
        {
            Nome = "Alice",
            Senha = "minhaSenha",
            NovaSenha = "outraSenha",
            TokenAcesso = "eyJhbGciOi",
            ClientSecret = "segredo",
            Password = "pwd",
            Authorization = "Bearer abc"
        })!;

        using var doc = JsonDocument.Parse(json);
        var raiz = doc.RootElement;

        Assert.Equal("Alice", raiz.GetProperty("nome").GetString());
        Assert.Equal(JsonLog.Mascara, raiz.GetProperty("senha").GetString());
        Assert.Equal(JsonLog.Mascara, raiz.GetProperty("novaSenha").GetString());
        Assert.Equal(JsonLog.Mascara, raiz.GetProperty("tokenAcesso").GetString());
        Assert.Equal(JsonLog.Mascara, raiz.GetProperty("clientSecret").GetString());
        Assert.Equal(JsonLog.Mascara, raiz.GetProperty("password").GetString());
        Assert.Equal(JsonLog.Mascara, raiz.GetProperty("authorization").GetString());
        Assert.DoesNotContain("minhaSenha", json);
        Assert.DoesNotContain("eyJhbGciOi", json);
        Assert.DoesNotContain("segredo", json);
    }

    [Fact]
    public void Serializar_DeveMascararCamposSigilososEmObjetosAninhadosEListas()
    {
        var json = JsonLog.Serializar(new
        {
            Usuarios = new[]
            {
                new { Nome = "A", Senha = "s1" },
                new { Nome = "B", Senha = "s2" }
            },
            Config = new { Jwt = new { Secret = "chave-super-secreta" } }
        })!;

        Assert.DoesNotContain("s1", json);
        Assert.DoesNotContain("s2", json);
        Assert.DoesNotContain("chave-super-secreta", json);
        Assert.Contains("\"nome\":\"A\"", json);
    }

    [Fact]
    public void Serializar_DeveOmitirPropriedadeComNaoLogar()
    {
        var json = JsonLog.Serializar(new DtoComDadoSensivel())!;

        Assert.Contains("Alice", json);
        Assert.DoesNotContain("cpf", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("123.456.789-00", json);
    }

    [Fact]
    public void Serializar_DeveTruncarTextoLongo()
    {
        var fotoBase64 = new string('A', JsonLog.TamanhoMaximoTexto + 100);
        var textoNoLimite = new string('B', JsonLog.TamanhoMaximoTexto);

        var json = JsonLog.Serializar(new { FotoPerfil = fotoBase64, Observacao = textoNoLimite, Lista = new[] { fotoBase64 } })!;

        using var doc = JsonDocument.Parse(json);
        Assert.Equal($"[{fotoBase64.Length} caracteres]", doc.RootElement.GetProperty("fotoPerfil").GetString());
        Assert.Equal(textoNoLimite, doc.RootElement.GetProperty("observacao").GetString());
        Assert.Equal($"[{fotoBase64.Length} caracteres]", doc.RootElement.GetProperty("lista")[0].GetString());
    }

    [Fact]
    public void Serializar_NuloDeveRetornarNulo()
    {
        Assert.Null(JsonLog.Serializar(null));
    }

    [Fact]
    public void Serializar_SenhaNulaPermaneceNula()
    {
        var json = JsonLog.Serializar(new { Senha = (string?)null })!;

        Assert.Equal("{\"senha\":null}", json);
    }

    [Theory]
    [InlineData("senha", true)]
    [InlineData("SenhaAtual", true)]
    [InlineData("refreshToken", true)]
    [InlineData("Authorization", true)]
    [InlineData("nome", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void EhNomeSigiloso_DeveIdentificarNomesSensiveis(string? nome, bool esperado)
    {
        Assert.Equal(esperado, JsonLog.EhNomeSigiloso(nome));
    }
}
