using App.Domain.DTO.Auth;
using App.Domain.Enums;
using App.Domain.Exceptions;
using Xunit;

namespace App.Tests.Security;

public class AuthDataTests
{
    [Theory]
    [InlineData("42.1", 42, TipoUsuario.Administrador)]
    [InlineData("7.2", 7, TipoUsuario.Cliente)]
    public void Parse_SubjectValidoDeveRetornarUsuarioEPermissao(string sub, int idEsperado, TipoUsuario permissaoEsperada)
    {
        var auth = AuthData.Parse(sub);

        Assert.Equal(idEsperado, auth.IdUsuario);
        Assert.Equal(permissaoEsperada, auth.Permissao);
        Assert.Equal(permissaoEsperada == TipoUsuario.Administrador, auth.EhAdministrador);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("42")]
    [InlineData("42.")]
    [InlineData(".1")]
    [InlineData("42.1.3")]
    [InlineData("x.1")]
    [InlineData("42.x")]
    [InlineData("0.1")]
    [InlineData("-5.1")]
    [InlineData("42,1")]
    public void Parse_SubjectMalformadoDeveLancarNaoAutenticado(string? sub)
    {
        Assert.Throws<NaoAutenticadoException>(() => AuthData.Parse(sub));
    }

    [Theory]
    [InlineData("42.0")]
    [InlineData("42.3")]
    [InlineData("42.99")]
    [InlineData("42.-1")]
    public void Parse_PermissaoDesconhecidaDeveLancarNaoAutenticado(string sub)
    {
        Assert.Throws<NaoAutenticadoException>(() => AuthData.Parse(sub));
    }

    [Theory]
    [InlineData(15, TipoUsuario.Administrador, "15.1")]
    [InlineData(3, TipoUsuario.Cliente, "3.2")]
    public void ToTokenSubject_DeveGerarFormatoIdPontoPermissaoEFazerRoundTrip(int id, TipoUsuario permissao, string esperado)
    {
        var auth = new AuthData(id, permissao);

        Assert.Equal(esperado, auth.ToTokenSubject());
        Assert.Equal(esperado, auth.ToString());

        var lido = AuthData.Parse(auth.ToTokenSubject());
        Assert.Equal(id, lido.IdUsuario);
        Assert.Equal(permissao, lido.Permissao);
    }
}
