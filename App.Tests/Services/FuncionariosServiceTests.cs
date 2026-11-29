using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repository;
using App.Tests.Helpers;
using Moq;
using Xunit;

namespace App.Tests.Services;

public class FuncionariosServiceTests
{
    private readonly Mock<IRepositoryBase<Funcionarios>> _funcionarioRepo = new();
    private readonly Mock<IUsuariosService> _usuariosService = new();
    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly List<Funcionarios> _funcionarios = [];
    private readonly FuncionariosService _service;

    public FuncionariosServiceTests()
    {
        _unitOfWork = MockHelper.CriarUnitOfWorkMock();
        MockHelper.ConfigurarQuery(_funcionarioRepo, _funcionarios);

        _service = new FuncionariosService(_funcionarioRepo.Object, _usuariosService.Object, _unitOfWork.Object);
    }

    [Fact]
    public void ListarAtivos_DeveRetornarApenasAtivosComDtoPublicoSemTelefone()
    {
        _funcionarios.AddRange([
            new Funcionarios { Id = 1, UsuarioId = 10, Ativo = true, Usuario = new Usuarios { Nome = "Marcos", NumeroTelefone = "55999991111", FotoPerfil = "base64" } },
            new Funcionarios { Id = 2, UsuarioId = 11, Ativo = false, Usuario = new Usuarios { Nome = "Inativo", NumeroTelefone = "55999992222" } }
        ]);

        var resultado = _service.ListarAtivos().ToList();

        Assert.Single(resultado);
        Assert.IsType<FuncionarioPublicoResponseDTO>(resultado[0]);
        Assert.Equal("Marcos", resultado[0].Nome);
        Assert.Null(typeof(FuncionarioPublicoResponseDTO).GetProperty("NumeroTelefone"));
    }

    [Fact]
    public void Cadastrar_DeveCriarUsuarioAdminEFuncionarioAtomicamentoEmTransacao()
    {
        _usuariosService.Setup(u => u.CadastrarComoAdmin("Diego", "55999990000", "senha123")).Returns(42);
        Funcionarios? inserido = null;
        _funcionarioRepo.Setup(r => r.Insert(It.IsAny<Funcionarios>())).Callback<Funcionarios>(f => inserido = f);

        _service.Cadastrar(new CadastrarFuncionarioRequestDTO
        {
            Nome = "Diego",
            NumeroTelefone = "55999990000",
            Senha = "senha123"
        });

        _unitOfWork.Verify(u => u.ExecuteInTransaction(It.IsAny<Action>()), Times.Once);
        Assert.NotNull(inserido);
        Assert.Equal(42, inserido!.UsuarioId);
        Assert.True(inserido.Ativo);
    }

    [Fact]
    public void AlterarStatus_DeveImpedirAutoDesativacaoDoProprioAdmin()
    {
        var proprio = new Funcionarios { Id = 5, UsuarioId = 99, Ativo = true };
        _funcionarioRepo.Setup(r => r.FindById(5)).Returns(proprio);

        var ex = Assert.Throws<InvalidOperationException>(() =>
            _service.AlterarStatus(id: 5, ativo: false, usuarioSolicitanteId: 99));

        Assert.Contains("próprio acesso", ex.Message, StringComparison.OrdinalIgnoreCase);
        _funcionarioRepo.Verify(r => r.Update(It.IsAny<Funcionarios>()), Times.Never);
    }

    [Fact]
    public void AlterarStatus_DevePermitirDesativarOutroFuncionario()
    {
        var outro = new Funcionarios { Id = 6, UsuarioId = 100, Ativo = true };
        _funcionarioRepo.Setup(r => r.FindById(6)).Returns(outro);

        _service.AlterarStatus(id: 6, ativo: false, usuarioSolicitanteId: 99);

        Assert.False(outro.Ativo);
        _funcionarioRepo.Verify(r => r.Update(outro), Times.Once);
    }
}
