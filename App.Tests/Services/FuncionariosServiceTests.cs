using App.Application.Services;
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

public class FuncionariosServiceTests
{
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepo = Substitute.For<IRepositoryBase<Funcionarios>>();
    private readonly IUsuariosService _usuariosService = Substitute.For<IUsuariosService>();
    private readonly ILogService _logService = Substitute.For<ILogService>();
    private readonly IUnitOfWork _unitOfWork;
    private readonly List<Funcionarios> _funcionarios = [];
    private readonly AuthData _admin = new(99, TipoUsuario.Administrador);
    private readonly FuncionariosService _service;

    public FuncionariosServiceTests()
    {
        _unitOfWork = MockHelper.CriarUnitOfWorkMock();
        MockHelper.ConfigurarQuery(_funcionarioRepo, _funcionarios);

        _service = new FuncionariosService(_funcionarioRepo, _usuariosService, _unitOfWork, _logService);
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
    public void ConfigurarAgenda_GravaARegraNormalizadaEAuditaAntesEDepois()
    {
        var funcionario = new Funcionarios { Id = 5, UsuarioId = 50, Ativo = true, Usuario = new Usuarios { Nome = "Marcos" } };
        _funcionarios.Add(funcionario);
        _funcionarioRepo.FindById(5).Returns(funcionario);

        _service.ConfigurarAgenda(new ConfigurarAgendaRequestDTO
        {
            FuncionarioId = 5,
            Modo = (int)ModoAberturaAgendaEnum.Semanal,
            DiaAbertura = (int)DayOfWeek.Sunday,
            HoraAbertura = new TimeSpan(8, 0, 30),
            UltimoDia = (int)DayOfWeek.Saturday,
            DiasJanela = 30
        }, _admin, MockHelper.IpTeste);

        Assert.Equal(ModoAberturaAgendaEnum.Semanal, funcionario.AgendaModo);
        Assert.Equal(DayOfWeek.Sunday, funcionario.AgendaDiaAbertura);
        Assert.Equal(TimeSpan.FromHours(8), funcionario.AgendaHoraAbertura);
        Assert.Equal(DayOfWeek.Saturday, funcionario.AgendaUltimoDia);
        Assert.Null(funcionario.AgendaDiasJanela);
        _funcionarioRepo.Received(1).Update(funcionario);
        _logService.Received(1).InsereLog(_admin, Arg.Is<string>(s => s.Contains("abertura da agenda")), MockHelper.IpTeste,
            50, Arg.Is<string?>(s => s!.Contains("Sempre aberta")), Arg.Is<string?>(s => s!.Contains("domingo")));

        var listado = _service.Listar().Single();
        Assert.Equal("Abre domingo às 08:00, liberando até sábado", listado.Agenda.Descricao);
        Assert.NotNull(listado.Agenda.AbertaAte);
        Assert.NotNull(listado.Agenda.ProximaAbertura);
    }

    [Fact]
    public void ConfigurarAgenda_FuncionarioInexistenteNaoGrava()
    {
        Assert.Throws<RegraNegocioException>(() => _service.ConfigurarAgenda(
            new ConfigurarAgendaRequestDTO { FuncionarioId = 77, Modo = 0 }, _admin, MockHelper.IpTeste));
        _funcionarioRepo.DidNotReceive().Update(Arg.Any<Funcionarios>());
    }

    [Fact]
    public void Cadastrar_DeveCriarUsuarioAdminEFuncionarioAtomicamentoEmTransacao()
    {
        _usuariosService.CadastrarComoAdmin("Diego", "55999990000", "senha123").Returns(42);
        Funcionarios? inserido = null;
        _funcionarioRepo.When(r => r.Insert(Arg.Any<Funcionarios>())).Do(c => inserido = c.Arg<Funcionarios>());

        _service.Cadastrar(new CadastrarFuncionarioRequestDTO
        {
            Nome = "Diego",
            NumeroTelefone = "55999990000",
            Senha = "senha123"
        }, _admin, MockHelper.IpTeste);

        _unitOfWork.Received(1).ExecuteInTransaction(Arg.Any<Func<Funcionarios>>());
        Assert.NotNull(inserido);
        Assert.Equal(42, inserido!.UsuarioId);
        Assert.True(inserido.Ativo);

        // Auditoria só depois da transação concluída, com o usuário criado como alvo
        Received.InOrder(() =>
        {
            _funcionarioRepo.Insert(Arg.Any<Funcionarios>());
            _logService.InsereLog(Arg.Is(_admin), Arg.Is<string>(s => s.Contains("Diego")), Arg.Is<string?>(MockHelper.IpTeste),
                Arg.Is<int?>(42), Arg.Any<string?>(), Arg.Any<string?>());
        });
    }

    [Fact]
    public void Cadastrar_FalhaNoCadastroDoUsuarioNaoDeveGravarAuditoria()
    {
        _usuariosService.CadastrarComoAdmin(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(_ => throw new RegraNegocioException("Já existe um cadastro para esse telefone."));

        Assert.Throws<RegraNegocioException>(() => _service.Cadastrar(new CadastrarFuncionarioRequestDTO
        {
            Nome = "Diego",
            NumeroTelefone = "55999990000",
            Senha = "senha123"
        }, _admin, MockHelper.IpTeste));

        _funcionarioRepo.DidNotReceive().Insert(Arg.Any<Funcionarios>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void AlterarStatus_DeveImpedirAutoDesativacaoDoProprioAdmin()
    {
        var proprio = new Funcionarios { Id = 5, UsuarioId = 99, Ativo = true };
        _funcionarioRepo.FindById(5).Returns(proprio);

        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.AlterarStatus(id: 5, ativo: false, _admin, MockHelper.IpTeste));

        Assert.Contains("próprio acesso", ex.Message, StringComparison.OrdinalIgnoreCase);
        _funcionarioRepo.DidNotReceive().Update(Arg.Any<Funcionarios>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void AlterarStatus_DevePermitirDesativarOutroFuncionario()
    {
        var outro = new Funcionarios { Id = 6, UsuarioId = 100, Ativo = true };
        _funcionarioRepo.FindById(6).Returns(outro);

        _service.AlterarStatus(id: 6, ativo: false, _admin, MockHelper.IpTeste);

        Assert.False(outro.Ativo);
        _funcionarioRepo.Received(1).Update(outro);
        _logService.Received(1).InsereLog(_admin, "Desativou o funcionário 6.", MockHelper.IpTeste, 100);
    }
}
