using System.Security.Cryptography;
using System.Text;
using App.Application.Services;
using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class LoginServiceTests
{
    private const string MensagemCredenciaisInvalidas = "Usuário ou senha inválidos.";

    private readonly IRepositoryBase<Usuarios> _usuarioRepo = Substitute.For<IRepositoryBase<Usuarios>>();
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepo = Substitute.For<IRepositoryBase<Funcionarios>>();
    private readonly ILogService _logService = Substitute.For<ILogService>();
    private readonly List<Usuarios> _usuarios = [];
    private readonly List<Funcionarios> _funcionarios = [];
    private readonly LoginService _service;

    public LoginServiceTests()
    {
        MockHelper.ConfigurarQuery(_usuarioRepo, _usuarios);
        MockHelper.ConfigurarQuery(_funcionarioRepo, _funcionarios);

        _service = new LoginService(_usuarioRepo, _funcionarioRepo, _logService);
    }

    private Usuarios AdicionarUsuario(int id, string nome, string senha, bool isAdmin = false)
    {
        var usuario = new Usuarios
        {
            Id = id,
            Nome = nome,
            NumeroTelefone = $"5599999{id:D4}",
            Senha = Criptografia.GeraHash(senha),
            IsAdmin = isAdmin
        };
        _usuarios.Add(usuario);
        return usuario;
    }

    [Fact]
    public void Logar_DeveRetornarAuthDataEUsuarioParaCredenciaisValidas()
    {
        AdicionarUsuario(10, "Admin", "Admin@123", isAdmin: true);

        var resultado = _service.Logar(new LoginUsuarioRequestDTO { Usuario = "  admin ", Senha = "Admin@123" }, MockHelper.IpTeste);

        Assert.Equal(10, resultado.Auth.IdUsuario);
        Assert.Equal(TipoUsuario.Administrador, resultado.Auth.Permissao);
        Assert.Equal(10, resultado.Usuario.Id);
        Assert.True(resultado.Usuario.IsAdmin);
        _logService.Received(1).InsereLog(resultado.Auth, "Login realizado.", MockHelper.IpTeste);
    }

    [Fact]
    public void Logar_UsuarioComumDeveReceberPermissaoCliente()
    {
        AdicionarUsuario(11, "Cliente", "senha123");

        var resultado = _service.Logar(new LoginUsuarioRequestDTO { Usuario = "Cliente", Senha = "senha123" }, null);

        Assert.Equal(TipoUsuario.Cliente, resultado.Auth.Permissao);
        Assert.False(resultado.Auth.EhAdministrador);
    }

    [Fact]
    public void Logar_DeveMigrarAutomaticamenteHashLegadoSha512ParaPbkdf2()
    {
        const string senha = "SenhaAntiga123";
        var hashSha512 = Convert.ToHexString(SHA512.HashData(Encoding.UTF8.GetBytes(senha))).ToLowerInvariant();
        var usuario = new Usuarios { Id = 5, Nome = "Legado", NumeroTelefone = "55999992222", Senha = hashSha512 };
        _usuarios.Add(usuario);
        _usuarioRepo.FindById(5).Returns(usuario);

        var resultado = _service.Logar(new LoginUsuarioRequestDTO { Usuario = "Legado", Senha = senha }, null);

        Assert.Equal(5, resultado.Auth.IdUsuario);
        Assert.StartsWith("pbkdf2-sha256$", usuario.Senha);
        Assert.True(Criptografia.VerificarHash(senha, usuario.Senha, out _));
        _usuarioRepo.Received(1).Update(usuario);
    }

    [Fact]
    public void Logar_HashAtualNaoDeveSerRegravado()
    {
        AdicionarUsuario(6, "Moderno", "senha123");

        _service.Logar(new LoginUsuarioRequestDTO { Usuario = "Moderno", Senha = "senha123" }, null);

        _usuarioRepo.DidNotReceive().Update(Arg.Any<Usuarios>());
    }

    [Fact]
    public void Logar_DeveBloquearFuncionarioInativo()
    {
        AdicionarUsuario(20, "BarbeiroInativo", "123456", isAdmin: true);
        _funcionarios.Add(new Funcionarios { Id = 1, UsuarioId = 20, Ativo = false });

        var ex = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Logar(new LoginUsuarioRequestDTO { Usuario = "BarbeiroInativo", Senha = "123456" }, MockHelper.IpTeste));

        Assert.Contains("inativo", ex.Message, StringComparison.OrdinalIgnoreCase);
        _logService.Received(1).InsereLog(null, "Login recusado: usuário inativo.", MockHelper.IpTeste, 20);
    }

    [Fact]
    public void Logar_SenhaErradaDeveRegistrarLoginRecusadoSemRevelarQualCampoFalhou()
    {
        AdicionarUsuario(30, "Maria", "senhaCorreta");

        var exSenhaErrada = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Logar(new LoginUsuarioRequestDTO { Usuario = "Maria", Senha = "senhaErrada" }, MockHelper.IpTeste));
        var exUsuarioInexistente = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Logar(new LoginUsuarioRequestDTO { Usuario = "NaoExiste", Senha = "senhaErrada" }, MockHelper.IpTeste));

        // Mesma mensagem para usuário inexistente e senha errada (sem enumeração de usuários)
        Assert.Equal(MensagemCredenciaisInvalidas, exSenhaErrada.Message);
        Assert.Equal(exSenhaErrada.Message, exUsuarioInexistente.Message);

        // Só a tentativa com usuário existente é auditada, sem auth e com o usuário como alvo
        _logService.Received(1).InsereLog(null, "Login recusado: senha inválida.", MockHelper.IpTeste, 30);
        _logService.ReceivedWithAnyArgs(1).InsereLog(default, default!, default);
        _usuarioRepo.DidNotReceive().Update(Arg.Any<Usuarios>());
    }

    [Theory]
    [InlineData("", "senha")]
    [InlineData("Maria", "")]
    [InlineData("   ", "   ")]
    public void Logar_CredenciaisVaziasDevemSerRecusadas(string usuario, string senha)
    {
        var ex = Assert.Throws<NaoAutenticadoException>(() =>
            _service.Logar(new LoginUsuarioRequestDTO { Usuario = usuario, Senha = senha }, null));

        Assert.Equal(MensagemCredenciaisInvalidas, ex.Message);
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void LogarAdmin_UsuarioComumDeveReceberAcessoNegado()
    {
        AdicionarUsuario(40, "Cliente", "senha123");

        var ex = Assert.Throws<AcessoNegadoException>(() =>
            _service.LogarAdmin(new LoginUsuarioRequestDTO { Usuario = "Cliente", Senha = "senha123" }, MockHelper.IpTeste));

        Assert.Contains("painel administrativo", ex.Message, StringComparison.OrdinalIgnoreCase);
        _logService.Received(1).InsereLog(
            Arg.Is<AuthData?>(a => a != null && a.IdUsuario == 40 && a.Permissao == TipoUsuario.Cliente),
            Arg.Is<string>(s => s.Contains("recusado")),
            Arg.Is<string?>(MockHelper.IpTeste),
            Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
        _logService.DidNotReceive().InsereLog(Arg.Any<AuthData?>(), Arg.Is("Login no painel administrativo realizado."),
            Arg.Any<string?>(), Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Fact]
    public void LogarAdmin_AdministradorDeveEntrarNoPainel()
    {
        AdicionarUsuario(41, "Gerente", "Admin@123", isAdmin: true);

        var resultado = _service.LogarAdmin(new LoginUsuarioRequestDTO { Usuario = "Gerente", Senha = "Admin@123" }, MockHelper.IpTeste);

        Assert.True(resultado.Auth.EhAdministrador);
        _logService.Received(1).InsereLog(resultado.Auth, "Login no painel administrativo realizado.", MockHelper.IpTeste);
    }

    [Fact]
    public void LogarAdmin_SenhaErradaDeveSerNaoAutenticadoENaoAcessoNegado()
    {
        AdicionarUsuario(42, "Gerente", "Admin@123", isAdmin: true);

        Assert.Throws<NaoAutenticadoException>(() =>
            _service.LogarAdmin(new LoginUsuarioRequestDTO { Usuario = "Gerente", Senha = "errada" }, null));
    }
}
