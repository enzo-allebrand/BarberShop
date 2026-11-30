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

public class HorariosFixosServiceTests
{
    private readonly IRepositoryBase<HorariosFixos> _horariosRepo = Substitute.For<IRepositoryBase<HorariosFixos>>();
    private readonly IRepositoryBase<Usuarios> _usuariosRepo = Substitute.For<IRepositoryBase<Usuarios>>();
    private readonly IRepositoryBase<Servicos> _servicosRepo = Substitute.For<IRepositoryBase<Servicos>>();
    private readonly ILogService _logService = Substitute.For<ILogService>();
    private readonly List<HorariosFixos> _horarios = [];
    private readonly AuthData _alice = new(7, TipoUsuario.Cliente);
    private readonly HorariosFixosService _service;

    public HorariosFixosServiceTests()
    {
        MockHelper.ConfigurarQuery(_horariosRepo, _horarios);
        _service = new HorariosFixosService(_horariosRepo, _usuariosRepo, _servicosRepo, _logService);
    }

    [Fact]
    public void Incluir_DeveIgnorarUsuarioIdDoRequestEUsarUsuarioAutenticado_PrevencaoIDOR()
    {
        _usuariosRepo.FindById(7).Returns(new Usuarios { Id = 7, Nome = "Alice" });
        _servicosRepo.FindById(1).Returns(new Servicos { Id = 1, Nome = "Corte", Ativo = true });

        HorariosFixos? salvo = null;
        _horariosRepo.When(r => r.Insert(Arg.Any<HorariosFixos>())).Do(c => salvo = c.Arg<HorariosFixos>());

        // Request manipulado tentando vincular ao usuarioId = 999
        _service.Incluir(new IncluirHorarioFixoRequestDTO
        {
            UsuarioId = 999,
            ServicoId = 1,
            DiaDaSemana = DayOfWeek.Friday,
            Horario = TimeSpan.FromHours(15),
            RepetirACadaSemanas = 2
        }, _alice, MockHelper.IpTeste);

        Assert.NotNull(salvo);
        Assert.Equal(7, salvo!.UsuarioId);
        _usuariosRepo.DidNotReceive().FindById(999);
    }

    [Fact]
    public void Incluir_DeveRejeitarServicoInativoOuFrequenciaInvalida()
    {
        _usuariosRepo.FindById(7).Returns(new Usuarios { Id = 7, Nome = "Alice" });
        _servicosRepo.FindById(2).Returns(new Servicos { Id = 2, Nome = "Desativado", Ativo = false });

        Assert.Throws<RegraNegocioException>(() => _service.Incluir(new IncluirHorarioFixoRequestDTO
        {
            ServicoId = 2,
            DiaDaSemana = DayOfWeek.Monday,
            Horario = TimeSpan.FromHours(10),
            RepetirACadaSemanas = 0
        }, _alice, null));

        Assert.Throws<RegraNegocioException>(() => _service.Incluir(new IncluirHorarioFixoRequestDTO
        {
            ServicoId = 2,
            DiaDaSemana = DayOfWeek.Monday,
            Horario = TimeSpan.FromHours(10),
            RepetirACadaSemanas = 1
        }, _alice, null));

        _horariosRepo.DidNotReceive().Insert(Arg.Any<HorariosFixos>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void ListarPorUsuario_DeveRetornarApenasHorariosDoUsuarioDoToken()
    {
        _horarios.AddRange([
            new HorariosFixos { Id = 1, UsuarioId = 7, DiaDaSemana = DayOfWeek.Monday, Horario = TimeSpan.FromHours(10), RepetirACadaSemanas = 1, Servico = new Servicos { Nome = "Corte" } },
            new HorariosFixos { Id = 2, UsuarioId = 99, DiaDaSemana = DayOfWeek.Monday, Horario = TimeSpan.FromHours(11), RepetirACadaSemanas = 1, Servico = new Servicos { Nome = "Barba" } }
        ]);

        var resultado = _service.ListarPorUsuario(_alice).ToList();

        var unico = Assert.Single(resultado);
        Assert.Equal(1, unico.Id);
        Assert.Equal("10:00", unico.Horario);
    }

    [Fact]
    public void Excluir_UsuarioComumNaoPodeExcluirHorarioDeOutroUsuario_PrevencaoIDOR()
    {
        var horarioDaVitima = new HorariosFixos { Id = 50, UsuarioId = 99 };
        _horariosRepo.FindById(50).Returns(horarioDaVitima);

        var ex = Assert.Throws<RegraNegocioException>(() =>
            _service.Excluir(id: 50, _alice, null));

        Assert.Contains("não encontrado", ex.Message, StringComparison.OrdinalIgnoreCase);
        _horariosRepo.DidNotReceive().Remove(Arg.Any<HorariosFixos>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void Excluir_DonoOuAdminPodeExcluirHorarioFixo()
    {
        var horario = new HorariosFixos { Id = 50, UsuarioId = 7 };
        _horariosRepo.FindById(50).Returns(horario);
        var admin = new AuthData(1, TipoUsuario.Administrador);

        _service.Excluir(id: 50, _alice, null);
        _service.Excluir(id: 50, admin, null);

        _horariosRepo.Received(2).Remove(horario);
        _logService.Received(1).InsereLog(admin, "Excluiu o horário fixo 50.", null, 7);
    }
}
