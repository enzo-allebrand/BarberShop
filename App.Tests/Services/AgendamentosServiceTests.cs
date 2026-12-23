using App.Application.Services;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;
using App.Tests.Helpers;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class AgendamentosServiceTests
{
    private readonly IRepositoryBase<Agendamentos> _agendamentoRepo = Substitute.For<IRepositoryBase<Agendamentos>>();
    private readonly IRepositoryBase<Servicos> _servicoRepo = Substitute.For<IRepositoryBase<Servicos>>();
    private readonly IRepositoryBase<Clientes> _clienteRepo = Substitute.For<IRepositoryBase<Clientes>>();
    private readonly IRepositoryBase<Usuarios> _usuarioRepo = Substitute.For<IRepositoryBase<Usuarios>>();
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepo = Substitute.For<IRepositoryBase<Funcionarios>>();
    private readonly IRepositoryBase<Parametros> _parametrosRepo = Substitute.For<IRepositoryBase<Parametros>>();
    private readonly IRepositoryBase<FolgasFeriados> _folgaRepo = Substitute.For<IRepositoryBase<FolgasFeriados>>();
    private readonly IRepositoryBase<HorariosFixos> _horariosFixosRepo = Substitute.For<IRepositoryBase<HorariosFixos>>();
    private readonly ILogService _logService = Substitute.For<ILogService>();
    private readonly ILogErroService _logErroService = Substitute.For<ILogErroService>();
    private readonly IUnitOfWork _unitOfWork;

    private readonly List<Agendamentos> _agendamentos = [];
    private readonly List<Servicos> _servicos = [];
    private readonly List<Clientes> _clientes = [];
    private readonly List<Usuarios> _usuarios = [];
    private readonly List<Funcionarios> _funcionarios = [];
    private readonly List<Parametros> _parametros = [];
    private readonly List<FolgasFeriados> _folgas = [];
    private readonly List<HorariosFixos> _horariosFixos = [];

    private readonly AuthData _admin = new(1, TipoUsuario.Administrador);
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
        MockHelper.ConfigurarQuery(_horariosFixosRepo, _horariosFixos);

        _parametros.Add(new Parametros
        {
            Id = 1,
            HorarioAbertura = TimeSpan.FromHours(9),
            HorarioFechamento = TimeSpan.FromHours(12),
            DiasFuncionamento = DiasFuncionamentoEnum.TodoDia,
            TelefonePrincipal = "55999990000"
        });

        _service = new AgendamentosService(
            _agendamentoRepo,
            _servicoRepo,
            _clienteRepo,
            _usuarioRepo,
            _funcionarioRepo,
            _parametrosRepo,
            _folgaRepo,
            _horariosFixosRepo,
            _unitOfWork,
            _logService,
            _logErroService,
            NullLogger<AgendamentosService>.Instance);
    }

    private (Servicos servico, Funcionarios funcionario, DateTime diaFuturo) ConfigurarCenarioPadrao()
    {
        var servico = new Servicos { Id = 1, Nome = "Corte", Duracao = TimeSpan.FromMinutes(60), Valor = 50m, Ativo = true };
        var funcionario = new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true, Usuario = new Usuarios { Id = 10, Nome = "Carlos" } };
        _servicos.Add(servico);
        _funcionarios.Add(funcionario);
        _servicoRepo.FindById(1).Returns(servico);

        var diaFuturo = DateTime.Today.AddDays(2);
        return (servico, funcionario, diaFuturo);
    }

    [Fact]
    public void ListarHorariosDisponiveis_DeveRejeitarServicoInativo()
    {
        _servicos.Add(new Servicos { Id = 1, Nome = "Inativo", Duracao = TimeSpan.FromMinutes(30), Valor = 30m, Ativo = false });
        _funcionarios.Add(new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true });

        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.ListarHorariosDisponiveis(DateTime.Today.AddDays(1), servicoId: 1, funcionarioId: 2, auth: null));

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

        var horarios = _service.ListarHorariosDisponiveis(dia, servico.Id, funcionario.Id, auth: null).ToList();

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

        _unitOfWork.When(u => u.AcquireBookingLock(funcionario.Id, dia))
            .Do(_ => ordemChamadas.Add("lock_booking"));
        _unitOfWork.When(u => u.AcquireKeyLock(2, "phone:55999998888"))
            .Do(_ => ordemChamadas.Add("lock_phone"));
        _agendamentoRepo.When(r => r.Insert(Arg.Any<Agendamentos>()))
            .Do(c =>
            {
                ordemChamadas.Add("insert");
                _agendamentos.Add(c.Arg<Agendamentos>());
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

        _service.Incluir(request, auth: null, ip: MockHelper.IpTeste);

        Assert.Equal(["lock_booking", "lock_phone", "insert"], ordemChamadas);
        Assert.Single(_agendamentos);
        Assert.Equal(StatusAgendamentoEnum.Pendente, _agendamentos[0].StatusAgendamento);

        // Segunda tentativa no mesmo horário (ou sobreposto 10:30) deve falhar!
        Assert.Throws<RegraNegocioException>(() => _service.Incluir(request, null, MockHelper.IpTeste));

        request.HorarioAgendamento = TimeSpan.FromHours(10.5);
        Assert.Throws<RegraNegocioException>(() => _service.Incluir(request, null, MockHelper.IpTeste));

        // Só a inclusão que deu certo vai para a auditoria
        _logService.Received(1).InsereLog(Arg.Is<AuthData?>(a => a == null), Arg.Is<string>(s => s.Contains("Solicitou o agendamento")),
            Arg.Is<string?>(MockHelper.IpTeste), Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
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
        _clienteRepo.FindById(50).Returns(clienteCadastrado);

        _service.Incluir(new CriarAgendamentoRequest
        {
            NomeCliente = "Nome Falso Malicioso",
            NumeroTelefoneCliente = "55999994444",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(9)
        }, null, null);

        Assert.Equal("Nome Oficial do Usuario", clienteCadastrado.Nome);
    }

    [Fact]
    public void Incluir_DeveRejeitarDataBloqueadaPorFeriado()
    {
        var (servico, funcionario, dia) = ConfigurarCenarioPadrao();
        _folgas.Add(new FolgasFeriados { Id = 1, ParametrosId = 1, Data = dia });

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Incluir(new CriarAgendamentoRequest
        {
            NomeCliente = "Lucas",
            NumeroTelefoneCliente = "55999991111",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(10)
        }, null, null));

        Assert.Contains("folga ou feriado", ex.Message, StringComparison.OrdinalIgnoreCase);
        _agendamentoRepo.DidNotReceive().Insert(Arg.Any<Agendamentos>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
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
        _agendamentoRepo.FindById(15).Returns(agendamento);

        var url = _service.AprovarSolicitacao(15, _admin, MockHelper.IpTeste);

        Assert.StartsWith("https://wa.me/55999995555?text=", url);
        Assert.Equal(StatusAgendamentoEnum.Aprovado, agendamento.StatusAgendamento);
        _logService.Received(1).InsereLog(_admin, "Aprovou a solicitação de agendamento 15.", MockHelper.IpTeste);

        // Cancelado não pode ser aprovado
        agendamento.StatusAgendamento = StatusAgendamentoEnum.Cancelado;
        Assert.Throws<RegraNegocioException>(() => _service.AprovarSolicitacao(15, _admin, MockHelper.IpTeste));
    }

    [Fact]
    public void Cancelar_DeveAlterarStatusParaCanceladoERejeitarSeJaCancelado()
    {
        var agendamento = new Agendamentos { Id = 22, StatusAgendamento = StatusAgendamentoEnum.Pendente };
        _agendamentoRepo.FindById(22).Returns(agendamento);

        _service.Cancelar(22, _admin, MockHelper.IpTeste);

        Assert.Equal(StatusAgendamentoEnum.Cancelado, agendamento.StatusAgendamento);
        _agendamentoRepo.Received(1).Update(agendamento);

        Assert.Throws<RegraNegocioException>(() => _service.Cancelar(22, _admin, MockHelper.IpTeste));
    }

    [Fact]
    public void Cancelar_DeveGravarAuditoriaDepoisDoUpdateEApenasQuandoDerCerto()
    {
        var agendamento = new Agendamentos { Id = 30, StatusAgendamento = StatusAgendamentoEnum.Pendente };
        _agendamentoRepo.FindById(30).Returns(agendamento);

        _service.Cancelar(30, _admin, MockHelper.IpTeste);

        Received.InOrder(() =>
        {
            _agendamentoRepo.Update(agendamento);
            _logService.InsereLog(_admin, "Cancelou o agendamento 30.", MockHelper.IpTeste);
        });

        _logService.ClearReceivedCalls();

        // Já cancelado: regra de negócio falha e nada vai para a auditoria
        Assert.Throws<RegraNegocioException>(() => _service.Cancelar(30, _admin, MockHelper.IpTeste));
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void Incluir_DevolveOResumoDaSolicitacaoParaATelaDeConfirmacao()
    {
        var (servico, funcionario, dia) = ConfigurarCenarioPadrao();
        _agendamentoRepo.When(r => r.Insert(Arg.Any<Agendamentos>()))
            .Do(c =>
            {
                var agendamento = c.Arg<Agendamentos>();
                agendamento.Id = 77;
                _agendamentos.Add(agendamento);
            });

        var resumo = _service.Incluir(new CriarAgendamentoRequest
        {
            NomeCliente = "  Pedro  ",
            NumeroTelefoneCliente = "(55) 99999-8888",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(10),
            Observacao = "Degradê"
        }, null, MockHelper.IpTeste);

        Assert.Equal(77, resumo.Id);
        Assert.Equal("Pedro", resumo.NomeCliente);
        Assert.Equal("55999998888", resumo.TelefoneCliente);
        Assert.Equal("Corte", resumo.Servico);
        Assert.Equal(50m, resumo.Valor);
        Assert.Equal(TimeSpan.FromMinutes(60), resumo.Duracao);
        Assert.Equal("Carlos", resumo.Profissional);
        Assert.Equal(dia.Date, resumo.DataAgendamento);
        Assert.Equal(TimeSpan.FromHours(10), resumo.HorarioAgendamento);
        Assert.Equal("Degradê", resumo.Observacao);
        Assert.Equal((int)StatusAgendamentoEnum.Pendente, resumo.StatusAgendamento);
    }

    [Fact]
    public void AgendaAberta_ClienteNaoVeNemAgendaDepoisDoUltimoDiaLiberadoMasOAdminSim()
    {
        var (servico, funcionario, dia) = ConfigurarCenarioPadrao();
        funcionario.AgendaModo = ModoAberturaAgendaEnum.JanelaMovel;
        funcionario.AgendaDiasJanela = 1; // até amanhã; o cenário agenda depois de amanhã

        Assert.Empty(_service.ListarHorariosDisponiveis(dia, servico.Id, funcionario.Id, auth: null));
        Assert.NotEmpty(_service.ListarHorariosDisponiveis(dia, servico.Id, funcionario.Id, _admin));

        var ex = Assert.Throws<RegraNegocioException>(() => _service.Incluir(new CriarAgendamentoRequest
        {
            NomeCliente = "Pedro",
            NumeroTelefoneCliente = "55999998888",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(9)
        }, null, MockHelper.IpTeste));

        Assert.Contains("A agenda de Carlos está aberta até", ex.Message);
        _agendamentoRepo.DidNotReceive().Insert(Arg.Any<Agendamentos>());

        // Encaixe do administrador passa.
        _service.IncluirManual(new CriarAgendamentoManualRequestDTO
        {
            NomeCliente = "Pedro",
            NumeroTelefoneCliente = "55999998888",
            ServicoId = servico.Id,
            FuncionarioId = funcionario.Id,
            DataAgendamento = dia,
            HorarioAgendamento = TimeSpan.FromHours(9)
        }, _admin, MockHelper.IpTeste);
        _agendamentoRepo.Received(1).Insert(Arg.Any<Agendamentos>());
    }

    [Fact]
    public void ObterPainel_TrazTodasAsPendentesESoAAgendaDoDiaEscolhido()
    {
        var servico = new Servicos { Id = 1, Nome = "Corte", Duracao = TimeSpan.FromMinutes(30), Valor = 40m, Ativo = true };
        var cliente = new Clientes { Id = 5, Nome = "Ana", NumeroTelefone = "55999990001" };
        var dia = DateTime.Today.AddDays(3);

        Agendamentos Novo(int id, DateTime data, int hora, StatusAgendamentoEnum status) => new()
        {
            Id = id,
            Clientes = cliente,
            Servicos = servico,
            DataAgendamento = data,
            HorarioAgendamento = TimeSpan.FromHours(hora),
            StatusAgendamento = status
        };

        _agendamentos.AddRange([
            Novo(1, dia.AddDays(5), 9, StatusAgendamentoEnum.Pendente),
            Novo(2, dia, 15, StatusAgendamentoEnum.Aprovado),
            Novo(3, dia, 10, StatusAgendamentoEnum.Cancelado),
            Novo(4, dia, 11, StatusAgendamentoEnum.Pendente),
            Novo(5, dia.AddDays(1), 9, StatusAgendamentoEnum.Aprovado)
        ]);

        var painel = _service.ObterPainel(dia.AddHours(14));

        Assert.Equal([4, 1], painel.Pendentes.Select(x => x.Id));
        Assert.Equal([3, 2], painel.AgendaDoDia.Select(x => x.Id));
        Assert.All(painel.AgendaDoDia, x =>
        {
            Assert.Equal("Ana", x.ClienteNome);
            Assert.False(x.ClienteTemFoto);
            Assert.Null(x.FuncionarioNome);
        });
    }

    /* =====================================================================
     * ROTINA SEMANAL DOS HORÁRIOS FIXOS (GerarAgendamentosFixosDaProximaSemana)
     * ===================================================================== */

    private static DateTime DataProximoFixo => DateTime.Today.AddDays(1);

    private (HorariosFixos fixo, Servicos servico) ConfigurarHorarioFixo(int usuarioId = 7)
    {
        var servico = new Servicos { Id = 1, Nome = "Corte", Duracao = TimeSpan.FromMinutes(60), Valor = 50m, Ativo = true };
        _servicoRepo.FindById(1).Returns(servico);

        var fixo = new HorariosFixos
        {
            Id = 1,
            UsuarioId = usuarioId,
            Usuario = new Usuarios { Id = usuarioId, Nome = "Alice", NumeroTelefone = "55999997777" },
            ServicoId = servico.Id,
            Servico = servico,
            DiaDaSemana = DataProximoFixo.DayOfWeek,
            Horario = TimeSpan.FromHours(10),
            RepetirACadaSemanas = 1,
            DataCriacao = DataProximoFixo
        };
        _horariosFixos.Add(fixo);

        return (fixo, servico);
    }

    [Fact]
    public void GerarAgendamentosFixos_SemFuncionarioAtivoNaoDeveCriarNada()
    {
        ConfigurarHorarioFixo();
        _funcionarios.Add(new Funcionarios { Id = 2, UsuarioId = 10, Ativo = false });

        var criados = _service.GerarAgendamentosFixosDaProximaSemana();

        Assert.Equal(0, criados);
        _unitOfWork.DidNotReceive().AcquireBookingLock(Arg.Any<int>(), Arg.Any<DateTime>());
        _agendamentoRepo.DidNotReceive().Insert(Arg.Any<Agendamentos>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void GerarAgendamentosFixos_DeveCriarAgendamentoPendenteQuandoHorarioEstiverLivre()
    {
        var (fixo, servico) = ConfigurarHorarioFixo();
        _funcionarios.Add(new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true });

        Agendamentos? inserido = null;
        _agendamentoRepo.When(r => r.Insert(Arg.Any<Agendamentos>())).Do(c => inserido = c.Arg<Agendamentos>());
        Clientes? clienteCriado = null;
        _clienteRepo.When(r => r.Insert(Arg.Any<Clientes>())).Do(c => clienteCriado = c.Arg<Clientes>());

        var criados = _service.GerarAgendamentosFixosDaProximaSemana();

        Assert.Equal(1, criados);
        Assert.NotNull(inserido);
        Assert.Equal(2, inserido!.FuncionarioId);
        Assert.Equal(DataProximoFixo, inserido.DataAgendamento);
        Assert.Equal(fixo.Horario, inserido.HorarioAgendamento);
        Assert.Equal(StatusAgendamentoEnum.Pendente, inserido.StatusAgendamento);
        Assert.Same(servico, inserido.Servicos);
        Assert.Equal("Agendamento Fixo Automático", inserido.Observacao);

        // Cliente vinculado ao usuário do horário fixo é criado quando não existe
        Assert.NotNull(clienteCriado);
        Assert.Equal(7, clienteCriado!.UsuarioId);
        Assert.Same(clienteCriado, inserido.Clientes);

        _unitOfWork.Received(1).AcquireBookingLock(2, DataProximoFixo);
        _logService.Received(1).InsereLog(Arg.Is<AuthData?>(a => a == null), Arg.Is<string>(s => s.Contains("criou 1 agendamento")),
            Arg.Is<string?>(ip => ip == null), Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
    }

    [Fact]
    public void GerarAgendamentosFixos_ErroEmUmHorarioNaoImpedeOsDemais()
    {
        ConfigurarHorarioFixo();
        _funcionarios.Add(new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true });
        var servicoRemovido = new Servicos { Id = 99, Nome = "Removido", Duracao = TimeSpan.FromMinutes(30), Ativo = true };
        _horariosFixos.Insert(0, new HorariosFixos
        {
            Id = 2,
            UsuarioId = 8,
            Usuario = new Usuarios { Id = 8, Nome = "Bruno", NumeroTelefone = "55999996666" },
            ServicoId = 99,
            Servico = servicoRemovido,
            DiaDaSemana = DataProximoFixo.DayOfWeek,
            Horario = TimeSpan.FromHours(9),
            RepetirACadaSemanas = 1,
            DataCriacao = DataProximoFixo
        });

        var criados = _service.GerarAgendamentosFixosDaProximaSemana();

        Assert.Equal(1, criados);
        _logErroService.Received(1).RegistrarInterno(Arg.Is<Exception>(e => e is RegraNegocioException), Arg.Any<AuthData?>());
    }

    [Fact]
    public void GerarAgendamentosFixos_ComConflitoDeveTentarProximoFuncionarioAtivo()
    {
        var (fixo, servico) = ConfigurarHorarioFixo();
        _funcionarios.AddRange([
            new Funcionarios { Id = 3, UsuarioId = 11, Ativo = true },
            new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true }
        ]);

        // Funcionário 2 (primeiro pela ordem de Id) já tem outro cliente às 09:30-10:30
        _agendamentos.Add(new Agendamentos
        {
            Id = 1,
            Clientes = new Clientes { Id = 99, Nome = "Outro" },
            Servicos = servico,
            FuncionarioId = 2,
            DataAgendamento = DataProximoFixo,
            HorarioAgendamento = TimeSpan.FromHours(9.5),
            StatusAgendamento = StatusAgendamentoEnum.Aprovado
        });

        Agendamentos? inserido = null;
        _agendamentoRepo.When(r => r.Insert(Arg.Any<Agendamentos>())).Do(c => inserido = c.Arg<Agendamentos>());

        var criados = _service.GerarAgendamentosFixosDaProximaSemana();

        Assert.Equal(1, criados);
        Assert.NotNull(inserido);
        Assert.Equal(3, inserido!.FuncionarioId);
        Assert.Equal(fixo.Horario, inserido.HorarioAgendamento);

        Received.InOrder(() =>
        {
            _unitOfWork.AcquireBookingLock(2, DataProximoFixo);
            _unitOfWork.AcquireBookingLock(3, DataProximoFixo);
        });
    }

    [Fact]
    public void GerarAgendamentosFixos_ClienteJaAgendadoNoHorarioNaoDeveDuplicarNemTentarOutroFuncionario()
    {
        var (fixo, servico) = ConfigurarHorarioFixo(usuarioId: 7);
        _funcionarios.AddRange([
            new Funcionarios { Id = 2, UsuarioId = 10, Ativo = true },
            new Funcionarios { Id = 3, UsuarioId = 11, Ativo = true }
        ]);

        var clienteDoUsuario = new Clientes { Id = 50, Nome = "Alice", NumeroTelefone = "55999997777", UsuarioId = 7 };
        _clientes.Add(clienteDoUsuario);
        _clienteRepo.FindById(50).Returns(clienteDoUsuario);

        _agendamentos.Add(new Agendamentos
        {
            Id = 1,
            Clientes = clienteDoUsuario,
            Servicos = servico,
            FuncionarioId = 3,
            DataAgendamento = DataProximoFixo,
            HorarioAgendamento = fixo.Horario,
            StatusAgendamento = StatusAgendamentoEnum.Pendente
        });

        var criados = _service.GerarAgendamentosFixosDaProximaSemana();

        Assert.Equal(0, criados);
        _agendamentoRepo.DidNotReceive().Insert(Arg.Any<Agendamentos>());
        _clienteRepo.DidNotReceive().Insert(Arg.Any<Clientes>());
        _unitOfWork.Received(1).AcquireBookingLock(Arg.Any<int>(), Arg.Any<DateTime>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }
}
