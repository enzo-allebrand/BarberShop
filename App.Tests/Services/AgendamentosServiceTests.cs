using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Repository;
using App.Tests.Helpers;
using Moq;
using Xunit;

namespace App.Tests.Services;

public class AgendamentosServiceTests
{
    private readonly Mock<IRepositoryBase<Agendamentos>> _agendamentoRepo = new();
    private readonly Mock<IRepositoryBase<Servicos>> _servicoRepo = new();
    private readonly Mock<IRepositoryBase<Clientes>> _clienteRepo = new();
    private readonly Mock<IRepositoryBase<Usuarios>> _usuarioRepo = new();
    private readonly Mock<IRepositoryBase<Funcionarios>> _funcionarioRepo = new();
    private readonly Mock<IRepositoryBase<Parametros>> _parametrosRepo = new();
    private readonly Mock<IRepositoryBase<FolgasFeriados>> _folgaRepo = new();
    private readonly Mock<IUnitOfWork> _unitOfWork;

    private readonly List<Agendamentos> _agendamentos = [];
    private readonly List<Servicos> _servicos = [];
    private readonly List<Clientes> _clientes = [];
    private readonly List<Usuarios> _usuarios = [];
    private readonly List<Funcionarios> _funcionarios = [];
    private readonly List<Parametros> _parametros = [];
    private readonly List<FolgasFeriados> _folgas = [];

    private readonly AgendamentosService _service;

    public AgendamentosServiceTests()
    {
        _unitOfWork = MockHelper.CriarUnitOfWorkMock();

        MockHelper.ConfigurarQuery(_agendamentoRepo, _agendamentos);
        MockHelper.ConfigurarQuery(_servicoRepo, _servicos);
        MockHelper.ConfigurarQuery(_clienteRepo, _clientes);
        MockHelper.ConfigurarQuery(_usuarioRepo, _usuarios);
        MockHelper.ConfigurarQuery(_funcionarioRepo, _funcionarios);
        MockHelper.ConfigurarQuery(_parametrosRepo, _parametros);
        MockHelper.ConfigurarQuery(_folgaRepo, _folgas);

        _parametros.Add(new Parametros
        {
            Id = 1,
            HorarioAbertura = TimeSpan.FromHours(9),
            HorarioFechamento = TimeSpan.FromHours(12),
            DiasFuncionamento = DiasFuncionamentoEnum.TodoDia,
            TelefonePrincipal = "55999990000"
        });

        _service = new AgendamentosService(
            _agendamentoRepo.Object,
            _servicoRepo.Object,
            _clienteRepo.Object,
            _usuarioRepo.Object,
            _funcionarioRepo.Object,
            _parametrosRepo.Object,
            _folgaRepo.Object,
            _unitOfWork.Object);
    }

    private (Servicos servico, Funcionarios funcionario, DateTime diaFuturo) ConfigurarCenarioPadrao()
    {
        var servico = new Servicos { Id = 1, Nome = "Corte", Duracao = TimeSpan.FromMinutes(60), Valor = 50m, Ativo = true };
        var funcionario = new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true };
        _servicos.Add(servico);
        _funcionarios.Add(funcionario);
        _servicoRepo.Setup(r => r.FindById(1)).Returns(servico);

        var diaFuturo = DateTime.Today.AddDays(2);
        return (servico, funcionario, diaFuturo);
    }

    [Fact]
    public void ListarHorariosDisponiveis_DeveRejeitarServicoInativo()
    {
        _servicos.Add(new Servicos { Id = 1, Nome = "Inativo", Duracao = TimeSpan.FromMinutes(30), Valor = 30m, Ativo = false });
        _funcionarios.Add(new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true });

        var ex = Assert.Throws<InvalidOperationException>(() =>
            _service.ListarHorariosDisponiveis(DateTime.Today.AddDays(1), servicoId: 1, funcionarioId: 2));

        Assert.Contains("não está disponível", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ListarHorariosDisponiveis_DeveIgnorarAgendamentoCanceladoEBloquearConflitoDeIntervalo()
    {
        var (servico, funcionario, dia) = ConfigurarCenarioPadrao();

        // 09:00-10:00 aprovado bloqueia 09:00 e 09:30; 11:00 cancelado NÃO bloqueia 11:00
        _agendamentos.Add(new Agendamentos
        {
            Id = 1,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(9),
            Servicos = servico,
            StatusAgendamento = StatusAgendamentoEnum.Aprovado
        });
        _agendamentos.Add(new Agendamentos
        {
            Id = 2,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(11),
            Servicos = servico,
            StatusAgendamento = StatusAgendamentoEnum.Cancelado
        });

        var horarios = _service.ListarHorariosDisponiveis(dia, servico.Id, funcionario.Id).ToList();

        Assert.DoesNotContain("09:00", horarios);
        Assert.DoesNotContain("09:30", horarios);
        Assert.Contains("10:00", horarios);
        Assert.Contains("10:30", horarios);
        Assert.Contains("11:00", horarios);
    }

    [Fact]
    public void Incluir_DeveExecutarSobTransacaoEAdvisoryLockImpedindoDuploAgendamento()
    {
        var (servico, funcionario, dia) = ConfigurarCenarioPadrao();
        var ordemChamadas = new List<string>();

        _unitOfWork.Setup(u => u.AcquireBookingLock(funcionario.Id, dia))
            .Callback(() => ordemChamadas.Add("lock_booking"));
        _unitOfWork.Setup(u => u.AcquireKeyLock(2, "phone:55999998888"))
            .Callback(() => ordemChamadas.Add("lock_phone"));
        _agendamentoRepo.Setup(r => r.Insert(It.IsAny<Agendamentos>()))
            .Callback<Agendamentos>(a =>
            {
                ordemChamadas.Add("insert");
                _agendamentos.Add(a);
            });

        var request = new CriarAgendamentoRequest
        {
            NomeCliente = "Pedro",
            NumeroTelefoneCliente = "(55) 99999-8888",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(10)
        };

        _service.Incluir(request);

        Assert.Equal(["lock_booking", "lock_phone", "insert"], ordemChamadas);
        Assert.Single(_agendamentos);
        Assert.Equal(StatusAgendamentoEnum.Pendente, _agendamentos[0].StatusAgendamento);

        // Segunda tentativa no mesmo horário (ou sobreposto 10:30) deve falhar!
        Assert.Throws<InvalidOperationException>(() => _service.Incluir(request));

        request.HorarioAgendamento = TimeSpan.FromHours(10.5);
        Assert.Throws<InvalidOperationException>(() => _service.Incluir(request));
    }

    [Fact]
    public void Incluir_AgendamentoAnonimoNaoDeveSobrescreverNomeDeClienteVinculadoAUsuario()
    {
        var (servico, funcionario, dia) = ConfigurarCenarioPadrao();
        var clienteCadastrado = new Clientes
        {
            Id = 50,
            Nome = "Nome Oficial do Usuario",
            NumeroTelefone = "55999994444",
            UsuarioId = 100
        };
        _clientes.Add(clienteCadastrado);
        _clienteRepo.Setup(r => r.FindById(50)).Returns(clienteCadastrado);

        _service.Incluir(new CriarAgendamentoRequest
        {
            NomeCliente = "Nome Falso Malicioso",
            NumeroTelefoneCliente = "55999994444",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(9)
        });

        Assert.Equal("Nome Oficial do Usuario", clienteCadastrado.Nome);
    }

    [Fact]
    public void Incluir_DeveRejeitarDataBloqueadaPorFeriado()
    {
        var (servico, funcionario, dia) = ConfigurarCenarioPadrao();
        _folgas.Add(new FolgasFeriados { Id = 1, ParametrosId = 1, Data = dia });

        var ex = Assert.Throws<InvalidOperationException>(() => _service.Incluir(new CriarAgendamentoRequest
        {
            NomeCliente = "Lucas",
            NumeroTelefoneCliente = "55999991111",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(10)
        }));

        Assert.Contains("folga ou feriado", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AprovarSolicitacao_DeveAprovarERetornarLinkWhatsappERejeitarCancelado()
    {
        var agendamento = new Agendamentos
        {
            Id = 15,
            DataAgendamento = DateTime.Today.AddDays(1),
            HorarioAgendamento = TimeSpan.FromHours(14),
            StatusAgendamento = StatusAgendamentoEnum.Pendente,
            Clientes = new Clientes { Nome = "Rafael", NumeroTelefone = "(55) 99999-5555" },
            Servicos = new Servicos { Nome = "Barba", Duracao = TimeSpan.FromMinutes(30) }
        };
        _agendamentos.Add(agendamento);
        _agendamentoRepo.Setup(r => r.FindById(15)).Returns(agendamento);

        var url = _service.AprovarSolicitacao(15);

        Assert.StartsWith("https://wa.me/55999995555?text=", url);
        Assert.Equal(StatusAgendamentoEnum.Aprovado, agendamento.StatusAgendamento);

        // Cancelado não pode ser aprovado
        agendamento.StatusAgendamento = StatusAgendamentoEnum.Cancelado;
        Assert.Throws<InvalidOperationException>(() => _service.AprovarSolicitacao(15));
    }

    [Fact]
    public void Cancelar_DeveAlterarStatusParaCanceladoERejeitarSeJaCancelado()
    {
        var agendamento = new Agendamentos { Id = 22, StatusAgendamento = StatusAgendamentoEnum.Pendente };
        _agendamentoRepo.Setup(r => r.FindById(22)).Returns(agendamento);

        _service.Cancelar(22);

        Assert.Equal(StatusAgendamentoEnum.Cancelado, agendamento.StatusAgendamento);
        _agendamentoRepo.Verify(r => r.Update(agendamento), Times.Once);

        Assert.Throws<InvalidOperationException>(() => _service.Cancelar(22));
    }
}
