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

public class ParametrosServiceTests
{
    private readonly IRepositoryBase<Parametros> _parametrosRepo = Substitute.For<IRepositoryBase<Parametros>>();
    private readonly IRepositoryBase<FolgasFeriados> _folgaRepo = Substitute.For<IRepositoryBase<FolgasFeriados>>();
    private readonly ILogService _logService = Substitute.For<ILogService>();
    private readonly IUnitOfWork _unitOfWork;
    private readonly List<Parametros> _parametros = [];
    private readonly List<FolgasFeriados> _folgas = [];
    private readonly AuthData _admin = new(1, TipoUsuario.Administrador);
    private readonly ParametrosService _service;

    public ParametrosServiceTests()
    {
        _unitOfWork = MockHelper.CriarUnitOfWorkMock();
        MockHelper.ConfigurarQuery(_parametrosRepo, _parametros);
        MockHelper.ConfigurarQuery(_folgaRepo, _folgas);

        _service = new ParametrosService(_parametrosRepo, _folgaRepo, _unitOfWork, _logService);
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
        Assert.Throws<RegraNegocioException>(() => _service.Salvar(new SalvarParametrosRequestDTO
        {
            HorarioAbertura = TimeSpan.FromHours(18),
            HorarioFechamento = TimeSpan.FromHours(18),
            DiasFuncionamento = DiasFuncionamentoEnum.AteSabado,
            TelefonePrincipal = "(55) 99999-0000"
        }, _admin, null));

        Assert.Throws<RegraNegocioException>(() => _service.Salvar(new SalvarParametrosRequestDTO
        {
            HorarioAbertura = TimeSpan.FromHours(9),
            HorarioFechamento = TimeSpan.FromHours(18),
            DiasFuncionamento = DiasFuncionamentoEnum.AteSabado,
            TelefonePrincipal = "123"
        }, _admin, null));

        // Validação falhou: nem transação nem auditoria
        _unitOfWork.DidNotReceive().ExecuteInTransaction(Arg.Any<Action>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void Salvar_DeveSincronizarFolgasEmLoteDentroDeTransacao()
    {
        var existente = new Parametros { Id = 1, HorarioAbertura = TimeSpan.FromHours(9), HorarioFechamento = TimeSpan.FromHours(18) };
        var folgaAntiga = new FolgasFeriados { Id = 10, ParametrosId = 1, Data = new DateTime(2026, 12, 25) };
        _parametros.Add(existente);
        _folgas.Add(folgaAntiga);

        _parametrosRepo.FindById(1).Returns(existente);
        _folgaRepo.FindById(10).Returns(folgaAntiga);

        _service.Salvar(new SalvarParametrosRequestDTO
        {
            HorarioAbertura = TimeSpan.FromHours(8),
            HorarioFechamento = TimeSpan.FromHours(19),
            DiasFuncionamento = DiasFuncionamentoEnum.TodoDia,
            TelefonePrincipal = "(55) 99999-1111",
            DatasFolgaFeriado = [new DateTime(2027, 1, 1), new DateTime(2027, 1, 1)] // duplicada deve ser deduplicada
        }, _admin, MockHelper.IpTeste);

        _unitOfWork.Received(1).ExecuteInTransaction(Arg.Any<Action>());
        _folgaRepo.Received(1).RemoveRange(Arg.Is<IEnumerable<FolgasFeriados>>(l => l.Count() == 1));
        _folgaRepo.Received(1).InsertRange(Arg.Is<IEnumerable<FolgasFeriados>>(l => l.Count() == 1));
        Assert.Equal(TimeSpan.FromHours(8), existente.HorarioAbertura);

        // Auditoria depois da transação, com o estado anterior (09:00) e o novo (08:00)
        Received.InOrder(() =>
        {
            _unitOfWork.ExecuteInTransaction(Arg.Any<Action>());
            _logService.InsereLog(
                Arg.Is(_admin),
                Arg.Is("Alterou os parâmetros da barbearia."),
                Arg.Is<string?>(MockHelper.IpTeste),
                Arg.Is<int?>(x => x == null),
                Arg.Is<string?>(antes => antes!.Contains("09:00")),
                Arg.Is<string?>(depois => depois!.Contains("08:00")));
        });
    }
}
