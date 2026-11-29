using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Repository;
using App.Tests.Helpers;
using Moq;
using Xunit;

namespace App.Tests.Services;

public class HorariosFixosServiceTests
{
    private readonly Mock<IRepositoryBase<HorariosFixos>> _horariosRepo = new();
    private readonly Mock<IRepositoryBase<Usuarios>> _usuariosRepo = new();
    private readonly Mock<IRepositoryBase<Servicos>> _servicosRepo = new();
    private readonly List<HorariosFixos> _horarios = [];
    private readonly HorariosFixosService _service;

    public HorariosFixosServiceTests()
    {
        MockHelper.ConfigurarQuery(_horariosRepo, _horarios);
        _service = new HorariosFixosService(_horariosRepo.Object, _usuariosRepo.Object, _servicosRepo.Object);
    }

    [Fact]
    public void Incluir_DeveIgnorarUsuarioIdDoRequestEUsarUsuarioAutenticado_PrevencaoIDOR()
    {
        _usuariosRepo.Setup(r => r.FindById(7)).Returns(new Usuarios { Id = 7, Nome = "Alice" });
        _servicosRepo.Setup(r => r.FindById(1)).Returns(new Servicos { Id = 1, Nome = "Corte", Ativo = true });

        HorariosFixos? salvo = null;
        _horariosRepo.Setup(r => r.Insert(It.IsAny<HorariosFixos>())).Callback<HorariosFixos>(h => salvo = h);

        // Request manipulado tentando vincular ao usuarioId = 999
        _service.Incluir(usuarioAutenticadoId: 7, new IncluirHorarioFixoRequestDTO
        {
            UsuarioId = 999,
            ServicoId = 1,
            DiaDaSemana = DayOfWeek.Friday,
            Horario = TimeSpan.FromHours(15),
            RepetirACadaSemanas = 2
        });

        Assert.NotNull(salvo);
        Assert.Equal(7, salvo!.UsuarioId);
    }

    [Fact]
    public void Incluir_DeveRejeitarServicoInativoOuFrequenciaInvalida()
    {
        _usuariosRepo.Setup(r => r.FindById(7)).Returns(new Usuarios { Id = 7, Nome = "Alice" });
        _servicosRepo.Setup(r => r.FindById(2)).Returns(new Servicos { Id = 2, Nome = "Desativado", Ativo = false });

        Assert.Throws<InvalidOperationException>(() => _service.Incluir(7, new IncluirHorarioFixoRequestDTO
        {
            ServicoId = 2,
            DiaDaSemana = DayOfWeek.Monday,
            Horario = TimeSpan.FromHours(10),
            RepetirACadaSemanas = 0
        }));

        Assert.Throws<InvalidOperationException>(() => _service.Incluir(7, new IncluirHorarioFixoRequestDTO
        {
            ServicoId = 2,
            DiaDaSemana = DayOfWeek.Monday,
            Horario = TimeSpan.FromHours(10),
            RepetirACadaSemanas = 1
        }));
    }

    [Fact]
    public void Excluir_UsuarioComumNaoPodeExcluirHorarioDeOutroUsuario_PrevencaoIDOR()
    {
        var horarioDaVitima = new HorariosFixos { Id = 50, UsuarioId = 99 };
        _horariosRepo.Setup(r => r.FindById(50)).Returns(horarioDaVitima);

        var ex = Assert.Throws<InvalidOperationException>(() =>
            _service.Excluir(id: 50, usuarioAutenticadoId: 7, isAdmin: false));

        Assert.Contains("não encontrado", ex.Message, StringComparison.OrdinalIgnoreCase);
        _horariosRepo.Verify(r => r.Remove(It.IsAny<HorariosFixos>()), Times.Never);
    }

    [Fact]
    public void Excluir_DonoOuAdminPodeExcluirHorarioFixo()
    {
        var horario = new HorariosFixos { Id = 50, UsuarioId = 7 };
        _horariosRepo.Setup(r => r.FindById(50)).Returns(horario);

        _service.Excluir(id: 50, usuarioAutenticadoId: 7, isAdmin: false);
        _service.Excluir(id: 50, usuarioAutenticadoId: 1, isAdmin: true);

        _horariosRepo.Verify(r => r.Remove(horario), Times.Exactly(2));
    }
}
