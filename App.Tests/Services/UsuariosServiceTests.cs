using System.Security.Cryptography;
using System.Text;
using App.Application.Services;
using App.Common;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repository;
using App.Tests.Helpers;
using Moq;
using Xunit;

namespace App.Tests.Services;

public class UsuariosServiceTests
{
    private readonly Mock<IRepositoryBase<Usuarios>> _usuarioRepo = new();
    private readonly Mock<IRepositoryBase<Funcionarios>> _funcionarioRepo = new();
    private readonly Mock<ITokenService> _tokenService = new();
    private readonly List<Usuarios> _usuarios = [];
    private readonly List<Funcionarios> _funcionarios = [];
    private readonly UsuariosService _service;

    public UsuariosServiceTests()
    {
        MockHelper.ConfigurarQuery(_usuarioRepo, _usuarios);
        MockHelper.ConfigurarQuery(_funcionarioRepo, _funcionarios);
        _tokenService.Setup(t => t.GerarToken(It.IsAny<Usuarios>())).Returns("jwt-token-valido");

        _service = new UsuariosService(_usuarioRepo.Object, _funcionarioRepo.Object, _tokenService.Object);
    }

    [Fact]
    public void Cadastrar_DeveCriarUsuarioComumComHashPbkdf2ETelefoneNormalizado()
    {
        Usuarios? inserido = null;
        _usuarioRepo.Setup(r => r.Insert(It.IsAny<Usuarios>())).Callback<Usuarios>(u => inserido = u);

        _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = "  Carlos Silva  ",
            NumeroTelefone = "(55) 99999-1234",
            Senha = "segredo123"
        });

        Assert.NotNull(inserido);
        Assert.Equal("Carlos Silva", inserido!.Nome);
        Assert.Equal("55999991234", inserido.NumeroTelefone);
        Assert.False(inserido.IsAdmin);
        Assert.StartsWith("pbkdf2-sha256$", inserido.Senha);
    }

    [Theory]
    [InlineData("", "55999991234", "123456")]
    [InlineData("Carlos", "55999991234", "12345")] // senha < 6 caracteres
    [InlineData("Carlos", "123", "123456")]        // telefone curto demais
    public void Cadastrar_DeveRejeitarDadosInvalidos(string nome, string telefone, string senha)
    {
        Assert.Throws<InvalidOperationException>(() => _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = nome,
            NumeroTelefone = telefone,
            Senha = senha
        }));
    }

    [Fact]
    public void Cadastrar_DeveRejeitarNomeOuTelefoneDuplicado()
    {
        _usuarios.Add(new Usuarios { Id = 1, Nome = "Joao", NumeroTelefone = "55999990000", Senha = Criptografia.GeraHash("123456") });

        var exNome = Assert.Throws<InvalidOperationException>(() => _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = "JOAO",
            NumeroTelefone = "55988887777",
            Senha = "senha123"
        }));
        Assert.Contains("usuário", exNome.Message, StringComparison.OrdinalIgnoreCase);

        var exTel = Assert.Throws<InvalidOperationException>(() => _service.Cadastrar(new CadastrarUsuarioRequestDTO
        {
            Nome = "Outro",
            NumeroTelefone = "(55) 99999-0000",
            Senha = "senha123"
        }));
        Assert.Contains("telefone", exTel.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Logar_DeveRetornarTokenJwtParaCredenciaisValidas()
    {
        _usuarios.Add(new Usuarios
        {
            Id = 10,
            Nome = "Admin",
            NumeroTelefone = "55999991111",
            Senha = Criptografia.GeraHash("Admin@123"),
            IsAdmin = true
        });

        var resultado = _service.Logar(new LoginUsuarioRequestDTO { Usuario = "admin", Senha = "Admin@123" });

        Assert.Equal(10, resultado.Id);
        Assert.True(resultado.IsAdmin);
        Assert.Equal("jwt-token-valido", resultado.Token);
    }

    [Fact]
    public void Logar_DeveMigrarAutomaticamenteHashLegadoSha512ParaPbkdf2()
    {
        const string senha = "SenhaAntiga123";
        var hashSha512 = Convert.ToHexString(SHA512.HashData(Encoding.UTF8.GetBytes(senha))).ToLowerInvariant();
        var usuario = new Usuarios { Id = 5, Nome = "Legado", NumeroTelefone = "55999992222", Senha = hashSha512 };
        _usuarios.Add(usuario);
        _usuarioRepo.Setup(r => r.FindById(5)).Returns(usuario);

        var resultado = _service.Logar(new LoginUsuarioRequestDTO { Usuario = "Legado", Senha = senha });

        Assert.Equal("jwt-token-valido", resultado.Token);
        Assert.StartsWith("pbkdf2-sha256$", usuario.Senha);
        _usuarioRepo.Verify(r => r.Update(usuario), Times.Once);
    }

    [Fact]
    public void Logar_DeveBloquearFuncionarioInativo()
    {
        _usuarios.Add(new Usuarios { Id = 20, Nome = "BarbeiroInativo", NumeroTelefone = "55999993333", Senha = Criptografia.GeraHash("123456"), IsAdmin = true });
        _funcionarios.Add(new Funcionarios { Id = 1, UsuarioId = 20, Ativo = false });

        var ex = Assert.Throws<UnauthorizedAccessException>(() =>
            _service.Logar(new LoginUsuarioRequestDTO { Usuario = "BarbeiroInativo", Senha = "123456" }));

        Assert.Contains("inativo", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Editar_DeveIgnorarIdDoRequestEAlterarApenasUsuarioAutenticado_PrevencaoIDOR()
    {
        var usuarioAutenticado = new Usuarios { Id = 7, Nome = "Alice", NumeroTelefone = "55999997777", Senha = "h" };
        var outroUsuario = new Usuarios { Id = 99, Nome = "Vitima", NumeroTelefone = "55999999999", Senha = "h" };
        _usuarios.AddRange([usuarioAutenticado, outroUsuario]);

        _usuarioRepo.Setup(r => r.FindById(7)).Returns(usuarioAutenticado);
        _usuarioRepo.Setup(r => r.FindById(99)).Returns(outroUsuario);

        // Atacante tenta alterar o usuário 99 manipulando request.Id
        _service.Editar(usuarioAutenticadoId: 7, new EditarUsuarioRequestDTO
        {
            Id = 99,
            Nome = "Alice Atualizada",
            NumeroTelefone = "(55) 99999-7777"
        });

        Assert.Equal("Alice Atualizada", usuarioAutenticado.Nome);
        Assert.Equal("Vitima", outroUsuario.Nome); // Vítima permanece intacta!
        _usuarioRepo.Verify(r => r.Update(usuarioAutenticado), Times.Once);
        _usuarioRepo.Verify(r => r.Update(outroUsuario), Times.Never);
    }

    [Fact]
    public void AtualizarFotoPerfil_DeveRejeitarArquivoFalsoComExtensaoJpg()
    {
        var usuario = new Usuarios { Id = 7, Nome = "Alice", NumeroTelefone = "55999997777", Senha = "h" };
        _usuarioRepo.Setup(r => r.FindById(7)).Returns(usuario);

        var bytesHtmlMalicioso = Encoding.UTF8.GetBytes("<script>alert('xss')</script>");

        var ex = Assert.Throws<InvalidOperationException>(() =>
            _service.AtualizarFotoPerfil(7, "foto.jpg", bytesHtmlMalicioso));

        Assert.Contains("imagem válida", ex.Message, StringComparison.OrdinalIgnoreCase);
        _usuarioRepo.Verify(r => r.Update(It.IsAny<Usuarios>()), Times.Never);
    }

    [Fact]
    public void AtualizarFotoPerfil_DeveAceitarJpegValidoEAtualizarUsuarioAutenticado()
    {
        var usuario = new Usuarios { Id = 7, Nome = "Alice", NumeroTelefone = "55999997777", Senha = "h" };
        _usuarioRepo.Setup(r => r.FindById(7)).Returns(usuario);
        var jpeg = MockHelper.CriarBytesJpegValidos();

        var base64 = _service.AtualizarFotoPerfil(7, "avatar.jpg", jpeg);

        Assert.Equal(Convert.ToBase64String(jpeg), base64);
        Assert.Equal(base64, usuario.FotoPerfil);
        _usuarioRepo.Verify(r => r.Update(usuario), Times.Once);
    }

    [Fact]
    public void Excluir_DeveImpedirAutoExclusaoEExclusaoDoUltimoAdmin()
    {
        var unicoAdmin = new Usuarios { Id = 1, Nome = "Admin", NumeroTelefone = "55999990001", IsAdmin = true, Senha = "h" };
        _usuarios.Add(unicoAdmin);
        _usuarioRepo.Setup(r => r.FindById(1)).Returns(unicoAdmin);

        Assert.Throws<InvalidOperationException>(() => _service.Excluir(id: 1, usuarioSolicitanteId: 1));
        Assert.Throws<InvalidOperationException>(() => _service.Excluir(id: 1, usuarioSolicitanteId: 2));
        _usuarioRepo.Verify(r => r.Remove(It.IsAny<Usuarios>()), Times.Never);
    }
}
