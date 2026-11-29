using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Repository;
using App.Tests.Helpers;
using Moq;
using Xunit;

namespace App.Tests.Services;

public class ParametrosServiceTests
{
    private readonly Mock<IRepositoryBase<Parametros>> _parametrosRepo = new();
    private readonly Mock<IRepositoryBase<FolgasFeriados>> _folgaRepo = new();
    private readonly Mock<IUnitOfWork> _unitOfWork;
    private readonly List<Parametros> _parametros = [];
    private readonly List<FolgasFeriados> _folgas = [];
    private readonly ParametrosService _service;

    public ParametrosServiceTests()
    {
        _unitOfWork = MockHelper.CriarUnitOfWorkMock();
        MockHelper.ConfigurarQuery(_parametrosRepo, _parametros);
        MockHelper.ConfigurarQuery(_folgaRepo, _folgas);

        _service = new ParametrosService(_parametrosRepo.Object, _folgaRepo.Object, _unitOfWork.Object);
    }

    [Fact]
    public void Obter_DeveRetornarPadraoQuandoBancoEstiverVazio()
    {
        var res = _service.Obter();

        Assert.Equal(TimeSpan.FromHours(9), res.HorarioAbertura);
        Assert.Equal(TimeSpan.FromHours(18), res.HorarioFechamento);
        Assert.Equal(DiasFuncionamentoEnum.AteSabado, res.DiasFuncionamento);
        Assert.Empty(res.DatasFolgaFeriado);
    }

    [Fact]
    public void Salvar_DeveRejeitarFechamentoMenorOuIgualAberturaETelefoneInvalido()
    {
        Assert.Throws<InvalidOperationException>(() => _service.Salvar(new SalvarParametrosRequestDTO
        {
            HorarioAbertura = TimeSpan.FromHours(18),
            HorarioFechamento = TimeSpan.FromHours(18),
            DiasFuncionamento = DiasFuncionamentoEnum.AteSabado,
            TelefonePrincipal = "(55) 99999-0000"
        }));

        Assert.Throws<InvalidOperationException>(() => _service.Salvar(new SalvarParametrosRequestDTO
        {
            HorarioAbertura = TimeSpan.FromHours(9),
            HorarioFechamento = TimeSpan.FromHours(18),
            DiasFuncionamento = DiasFuncionamentoEnum.AteSabado,
            TelefonePrincipal = "123"
        }));
    }

    [Fact]
    public void Salvar_DeveSincronizarFolgasEmLoteDentroDeTransacao()
    {
        var existente = new Parametros { Id = 1, HorarioAbertura = TimeSpan.FromHours(9), HorarioFechamento = TimeSpan.FromHours(18) };
        var folgaAntiga = new FolgasFeriados { Id = 10, ParametrosId = 1, Data = new DateTime(2026, 12, 25) };
        _parametros.Add(existente);
        _folgas.Add(folgaAntiga);

        _parametrosRepo.Setup(r => r.FindById(1)).Returns(existente);
        _folgaRepo.Setup(r => r.FindById(10)).Returns(folgaAntiga);

        _service.Salvar(new SalvarParametrosRequestDTO
        {
            HorarioAbertura = TimeSpan.FromHours(8),
            HorarioFechamento = TimeSpan.FromHours(19),
            DiasFuncionamento = DiasFuncionamentoEnum.TodoDia,
            TelefonePrincipal = "(55) 99999-1111",
            DatasFolgaFeriado = [new DateTime(2027, 1, 1), new DateTime(2027, 1, 1)] // duplicada deve ser deduplicada
        });

        _unitOfWork.Verify(u => u.ExecuteInTransaction(It.IsAny<Action>()), Times.Once);
        _folgaRepo.Verify(r => r.RemoveRange(It.Is<IEnumerable<FolgasFeriados>>(l => l.Count() == 1)), Times.Once);
        _folgaRepo.Verify(r => r.InsertRange(It.Is<IEnumerable<FolgasFeriados>>(l => l.Count() == 1)), Times.Once);
    }
}
