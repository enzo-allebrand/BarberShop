using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Repository;
using App.Tests.Helpers;
using Moq;
using Xunit;

namespace App.Tests.Services;

public class ServicosServiceTests
{
    private readonly Mock<IRepositoryBase<Servicos>> _servicoRepo = new();
    private readonly List<Servicos> _servicos = [];
    private readonly ServicosService _service;

    public ServicosServiceTests()
    {
        MockHelper.ConfigurarQuery(_servicoRepo, _servicos);
        _service = new ServicosService(_servicoRepo.Object);
    }

    [Fact]
    public void Incluir_DeveCadastrarServicoValidoAtivo()
    {
        Servicos? inserido = null;
        _servicoRepo.Setup(r => r.Insert(It.IsAny<Servicos>())).Callback<Servicos>(s => inserido = s);

        _service.Incluir(new CriarServicoRequestDTO
        {
            Nome = "  Corte Degradê  ",
            Descricao = "  Acabamento na navalha  ",
            Duracao = TimeSpan.FromMinutes(45),
            Valor = 55m
        });

        Assert.NotNull(inserido);
        Assert.Equal("Corte Degradê", inserido!.Nome);
        Assert.Equal("Acabamento na navalha", inserido.Descricao);
        Assert.True(inserido.Ativo);
    }

    [Theory]
    [InlineData("", 30, 50)]
    [InlineData("Corte", 2, 50)]     // menor que 5 minutos
    [InlineData("Corte", 500, 50)]   // maior que 8 horas
    [InlineData("Corte", 30, 0)]     // valor inválido
    public void Incluir_DeveRejeitarRegrasDeNegocioInvalidas(string nome, int duracaoMin, decimal valor)
    {
        Assert.Throws<InvalidOperationException>(() => _service.Incluir(new CriarServicoRequestDTO
        {
            Nome = nome,
            Duracao = TimeSpan.FromMinutes(duracaoMin),
            Valor = valor
        }));
    }

    [Fact]
    public void AlterarStatus_DeveAtualizarOuFalharQuandoNaoEncontrado()
    {
        var servico = new Servicos { Id = 1, Nome = "Barba", Ativo = true };
        _servicoRepo.Setup(r => r.FindById(1)).Returns(servico);

        var ok = _service.AlterarStatus(1, false);

        Assert.True(ok);
        Assert.False(servico.Ativo);
        Assert.Throws<InvalidOperationException>(() => _service.AlterarStatus(999, true));
    }
}
