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

public class ServicosServiceTests
{
    private readonly IRepositoryBase<Servicos> _servicoRepo = Substitute.For<IRepositoryBase<Servicos>>();
    private readonly ILogService _logService = Substitute.For<ILogService>();
    private readonly List<Servicos> _servicos = [];
    private readonly AuthData _admin = new(1, TipoUsuario.Administrador);
    private readonly ServicosService _service;

    public ServicosServiceTests()
    {
        MockHelper.ConfigurarQuery(_servicoRepo, _servicos);
        _service = new ServicosService(_servicoRepo, _logService);
    }

    [Fact]
    public void Incluir_DeveCadastrarServicoValidoAtivo()
    {
        Servicos? inserido = null;
        _servicoRepo.When(r => r.Insert(Arg.Any<Servicos>())).Do(c => inserido = c.Arg<Servicos>());

        _service.Incluir(new CriarServicoRequestDTO
        {
            Nome = "  Corte Degradê  ",
            Descricao = "  Acabamento na navalha  ",
            Duracao = TimeSpan.FromMinutes(45),
            Valor = 55m
        }, _admin, MockHelper.IpTeste);

        Assert.NotNull(inserido);
        Assert.Equal("Corte Degradê", inserido!.Nome);
        Assert.Equal("Acabamento na navalha", inserido.Descricao);
        Assert.True(inserido.Ativo);

        // Auditoria gravada uma única vez, depois do Insert
        Received.InOrder(() =>
        {
            _servicoRepo.Insert(Arg.Any<Servicos>());
            _logService.InsereLog(Arg.Is(_admin), Arg.Is<string>(s => s.Contains("Cadastrou o serviço") && s.Contains("Corte Degradê")),
                Arg.Is<string?>(MockHelper.IpTeste), Arg.Any<int?>(), Arg.Any<string?>(), Arg.Any<string?>());
        });
        _logService.ReceivedWithAnyArgs(1).InsereLog(default, default!, default);
    }

    [Theory]
    [InlineData("", 30, 50)]
    [InlineData("Corte", 2, 50)]     // menor que 5 minutos
    [InlineData("Corte", 500, 50)]   // maior que 8 horas
    [InlineData("Corte", 30, 0)]     // valor inválido
    public void Incluir_DeveRejeitarRegrasDeNegocioInvalidas(string nome, int duracaoMin, decimal valor)
    {
        Assert.Throws<RegraNegocioException>(() => _service.Incluir(new CriarServicoRequestDTO
        {
            Nome = nome,
            Duracao = TimeSpan.FromMinutes(duracaoMin),
            Valor = valor
        }, _admin, MockHelper.IpTeste));

        // Validação falhou: nada gravado e nada auditado
        _servicoRepo.DidNotReceive().Insert(Arg.Any<Servicos>());
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }

    [Fact]
    public void AlterarStatus_DeveAtualizarOuFalharQuandoNaoEncontrado()
    {
        var servico = new Servicos { Id = 1, Nome = "Barba", Ativo = true };
        _servicoRepo.FindById(1).Returns(servico);

        _service.AlterarStatus(1, false, _admin, MockHelper.IpTeste);

        Assert.False(servico.Ativo);
        _servicoRepo.Received(1).Update(servico);
        _logService.Received(1).InsereLog(_admin, "Desativou o serviço 1 (Barba).", MockHelper.IpTeste);

        _logService.ClearReceivedCalls();
        Assert.Throws<RegraNegocioException>(() => _service.AlterarStatus(999, true, _admin, MockHelper.IpTeste));
        _logService.DidNotReceiveWithAnyArgs().InsereLog(default, default!, default);
    }
}
