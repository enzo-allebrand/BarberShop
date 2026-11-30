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

public class UsuariosServiceTests
{
    private readonly IRepositoryBase<Usuarios> _usuarioRepo = Substitute.For<IRepositoryBase<Usuarios>>();
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepo = Substitute.For<IRepositoryBase<Funcionarios>>();
    private readonly ILogService _logService = Substitute.For<ILogService>();
    private readonly List<Usuarios> _usuarios = [];
    private readonly List<Funcionarios> _funcionarios = [];
    private readonly UsuariosService _service;

    public UsuariosServiceTests()
    {
        MockHelper.ConfigurarQuery(_usuarioRepo, _usuarios);
        MockHelper.ConfigurarQuery(_funcionarioRepo, _funcionarios);

        _service = new UsuariosService(_usuarioRepo, _funcionarioRepo, _logService);
    }

    [Fact]
    public void Cadastrar_DeveCriarUsuarioComumComHashPbkdf2ETelefoneNormalizado()
    {
        Usuarios? inserido = null;
        _usuarioRepo.When(r => r.Insert(Arg.Any<Usuarios>())).Do(c => inserido = c.Arg<Usuarios>());

        _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = "  Carlos Silva  ",
            NumeroTelefone = "(55) 99999-1234",
            Senha = "segredo123"
        }, MockHelper.IpTeste);

        Assert.NotNull(inserido);
        Assert.Equal("Carlos Silva", inserido!.Nome);
        Assert.Equal("55999991234", inserido.NumeroTelefone);
        Assert.False(inserido.IsAdmin);
        Assert.StartsWith("pbkdf2-sha256$", inserido.Senha);

        // Auditoria gravada depois do Insert, sem auth (cadastro anônimo)
        Received.InOrder(() =>
        {
            _usuarioRepo.Insert(Arg.Any<Usuarios>());
            _logService.InsereLog(Arg.Is<AuthData?>(a => a == null), Arg.Is<string>(s => s.Contains("Carlos Silva")), Arg.Is<string?>(MockHelper.IpTeste),
                Arg.Any<int?>(), Arg.Is<string?>(x => x == null), Arg.Is<string?>(x => x == null));
        });
    }

    [Theory]
    [InlineData("", "55999991234", "123456")]
    [InlineData("Carlos", "55999991234", "12345")] // senha < 6 caracteres
    [InlineData("Carlos", "123", "123456")]        // telefone curto demais
    public void Cadastrar_DeveRejeitarDadosInvalidos(string nome, string telefone, string senha)
    {
        Assert.Throws<RegraNegocioException>(() => _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = nome,
            NumeroTelefone = telefone,
            Senha = senha
        }, MockHelper.IpTeste));

        _usuarioRepo.DidNotReceive().Insert(Arg.Any<Usuarios>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void Cadastrar_DeveRejeitarNomeOuTelefoneDuplicado()
    {
        _usuarios.Add(new Usuarios { Id = 1, Nome = "Joao", NumeroTelefone = "55999990000", Senha = Criptografia.GeraHash("123456") });

        var exNome = Assert.Throws<RegraNegocioException>(() => _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = "JOAO",
            NumeroTelefone = "55988887777",
            Senha = "senha123"
        }, null));
        Assert.Contains("usuário", exNome.Message, StringComparison.OrdinalIgnoreCase);

        var exTel = Assert.Throws<RegraNegocioException>(() => _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = "Outro",
            NumeroTelefone = "(55) 99999-0000",
            Senha = "senha123"
        }, null));
        Assert.Contains("telefone", exTel.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ObterPerfil_DeveUsarIdDoTokenEBloquearFuncionarioInativo()
    {
        _usuarios.Add(new Usuarios { Id = 7, Nome = "Alice", NumeroTelefone = "55999997777", Senha = "h" });
        _usuarios.Add(new Usuarios { Id = 20, Nome = "BarbeiroInativo", NumeroTelefone = "55999993333", Senha = "h", IsAdmin = true });
        _funcionarios.Add(new Funcionarios { Id = 1, UsuarioId = 20, Ativo = false });

        var perfil = _service.ObterPerfil(new AuthData(7, TipoUsuario.Cliente));
        Assert.Equal(7, perfil.Id);
        Assert.Equal("Alice", perfil.Nome);

        Assert.Throws<NaoAutenticadoException>(() => _service.ObterPerfil(new AuthData(20, TipoUsuario.Administrador)));
        Assert.Throws<NaoAutenticadoException>(() => _service.ObterPerfil(new AuthData(404, TipoUsuario.Cliente)));
    }

    [Fact]
    public void Editar_DeveIgnorarIdDoRequestEAlterarApenasUsuarioAutenticado_PrevencaoIDOR()
    {
        var usuarioAutenticado = new Usuarios { Id = 7, Nome = "Alice", NumeroTelefone = "55999997777", Senha = "h" };
        var outroUsuario = new Usuarios { Id = 99, Nome = "Vitima", NumeroTelefone = "55999999999", Senha = "h" };
        _usuarios.AddRange([usuarioAutenticado, outroUsuario]);

        _usuarioRepo.FindById(7).Returns(usuarioAutenticado);
        _usuarioRepo.FindById(99).Returns(outroUsuario);
        var auth = new AuthData(7, TipoUsuario.Cliente);

        // Atacante tenta alterar o usuário 99 manipulando request.Id
        _service.Editar(new EditarUsuarioRequestDTO
        {
            Id = 99,
            Nome = "Alice Atualizada",
            NumeroTelefone = "(55) 99999-7777"
        }, auth, MockHelper.IpTeste);

        Assert.Equal("Alice Atualizada", usuarioAutenticado.Nome);
        Assert.Equal("Vitima", outroUsuario.Nome); // Vítima permanece intacta!
        _usuarioRepo.Received(1).Update(usuarioAutenticado);
        _usuarioRepo.DidNotReceive().Update(outroUsuario);

        // Auditoria com antes/depois dos dados alterados
        _logService.Received(1).InsereLog(
            Arg.Is(auth),
            Arg.Is("Alterou os próprios dados cadastrais."),
            Arg.Is<string?>(MockHelper.IpTeste),
            Arg.Is<int?>(x => x == null),
            Arg.Is<string?>(antes => antes!.Contains("\"Alice\"")),
            Arg.Is<string?>(depois => depois!.Contains("Alice Atualizada")));
    }

    [Fact]
    public void AtualizarFotoPerfil_DeveRejeitarArquivoFalsoComExtensaoJpg()
    {
        var usuario = new Usuarios { Id = 7, Nome = "Alice", NumeroTelefone = "55999997777", Senha = "h" };
        _usuarioRepo.FindById(7).Returns(usuario);

        var bytesHtmlMalicioso = Encoding.UTF8.GetBytes("<script>alert('xss')</script>");

        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.AtualizarFotoPerfil("foto.jpg", bytesHtmlMalicioso, new AuthData(7, TipoUsuario.Cliente), null));

        Assert.Contains("imagem válida", ex.Message, StringComparison.OrdinalIgnoreCase);
        _usuarioRepo.DidNotReceive().Update(Arg.Any<Usuarios>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void AtualizarFotoPerfil_DeveAceitarJpegValidoEAtualizarUsuarioAutenticado()
    {
        var usuario = new Usuarios { Id = 7, Nome = "Alice", NumeroTelefone = "55999997777", Senha = "h" };
        _usuarioRepo.FindById(7).Returns(usuario);
        var jpeg = MockHelper.CriarBytesJpegValidos();

        var base64 = _service.AtualizarFotoPerfil("avatar.jpg", jpeg, new AuthData(7, TipoUsuario.Cliente), null);

        Assert.Equal(Convert.ToBase64String(jpeg), base64);
        Assert.Equal(base64, usuario.FotoPerfil);
        _usuarioRepo.Received(1).Update(usuario);
    }

    [Fact]
    public void Excluir_DeveImpedirAutoExclusaoEExclusaoDoUltimoAdmin()
    {
        var unicoAdmin = new Usuarios { Id = 1, Nome = "Admin", NumeroTelefone = "55999990001", IsAdmin = true, Senha = "h" };
        _usuarios.Add(unicoAdmin);
        _usuarioRepo.FindById(1).Returns(unicoAdmin);

        var exAuto = Assert.Throws<RegraNegocioException>(() =>
            _service.Excluir(id: 1, new AuthData(1, TipoUsuario.Administrador), null));
        Assert.Contains("própria conta", exAuto.Message, StringComparison.OrdinalIgnoreCase);

        var exUltimo = Assert.Throws<RegraNegocioException>(() =>
            _service.Excluir(id: 1, new AuthData(2, TipoUsuario.Administrador), null));
        Assert.Contains("último administrador", exUltimo.Message, StringComparison.OrdinalIgnoreCase);

        _usuarioRepo.DidNotReceive().Remove(Arg.Any<Usuarios>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void Excluir_DeveRemoverEGravarAuditoriaComEstadoAnteriorSemSenha()
    {
        var admin = new Usuarios { Id = 1, Nome = "Admin", NumeroTelefone = "55999990001", IsAdmin = true, Senha = "h" };
        var cliente = new Usuarios { Id = 5, Nome = "Cliente", NumeroTelefone = "55999990005", Senha = "hash-secreto" };
        _usuarios.AddRange([admin, cliente]);
        _usuarioRepo.FindById(5).Returns(cliente);
        var auth = new AuthData(1, TipoUsuario.Administrador);

        _service.Excluir(5, auth, MockHelper.IpTeste);

        Received.InOrder(() =>
        {
            _usuarioRepo.Remove(cliente);
            _logService.InsereLog(Arg.Is(auth), Arg.Any<string>(), Arg.Is<string?>(MockHelper.IpTeste), Arg.Is<int?>(5), Arg.Any<string?>(), Arg.Any<string?>());
        });
        _logService.Received(1).InsereLog(Arg.Is(auth), Arg.Any<string>(), Arg.Is<string?>(MockHelper.IpTeste), Arg.Is<int?>(5),
            Arg.Is<string?>(antes => antes!.Contains("Cliente") && !antes.Contains("hash-secreto")), Arg.Is<string?>(x => x == null));
    }
}
