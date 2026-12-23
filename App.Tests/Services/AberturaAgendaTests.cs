using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Exceptions;
using Xunit;

namespace App.Tests.Services;

public class AberturaAgendaTests
{
    // Domingo 08:00 libera até sábado (exemplo do pedido).
    private static readonly AberturaAgenda.Configuracao DomingoAteSabado =
        new(ModoAberturaAgendaEnum.Semanal, DayOfWeek.Sunday, TimeSpan.FromHours(8), DayOfWeek.Saturday, null);

    [Fact]
    public void Semanal_NoMeioDaSemanaLiberaAteOSabadoEAvisaAProximaAbertura()
    {
        var quartaFeira = new DateTime(2026, 12, 23, 10, 0, 0);

        Assert.Equal(new DateTime(2026, 12, 26), AberturaAgenda.UltimoDiaLiberado(DomingoAteSabado, quartaFeira));
        Assert.Equal(new DateTime(2026, 12, 27, 8, 0, 0), AberturaAgenda.ProximaAbertura(DomingoAteSabado, quartaFeira));
    }

    [Fact]
    public void Semanal_DomingoAntesDaHoraAindaNaoLiberaASemanaNova()
    {
        var domingoCedo = new DateTime(2026, 12, 27, 7, 59, 0);
        var domingoNaHora = new DateTime(2026, 12, 27, 8, 0, 0);

        Assert.Equal(new DateTime(2026, 12, 26), AberturaAgenda.UltimoDiaLiberado(DomingoAteSabado, domingoCedo));
        Assert.Equal(new DateTime(2027, 1, 2), AberturaAgenda.UltimoDiaLiberado(DomingoAteSabado, domingoNaHora));
        Assert.Equal(new DateTime(2027, 1, 3, 8, 0, 0), AberturaAgenda.ProximaAbertura(DomingoAteSabado, domingoNaHora));
    }

    [Fact]
    public void Semanal_UltimoDiaIgualAoDaAberturaLiberaASemanaInteira()
    {
        var sabadoASabado = DomingoAteSabado with { DiaAbertura = DayOfWeek.Saturday, HoraAbertura = TimeSpan.FromHours(18) };

        Assert.Equal(new DateTime(2027, 1, 2), AberturaAgenda.UltimoDiaLiberado(sabadoASabado, new DateTime(2026, 12, 26, 18, 0, 0)));
    }

    [Fact]
    public void JanelaMovel_AvancaTodoDiaESempreAbertaNaoTemLimite()
    {
        var janela = new AberturaAgenda.Configuracao(ModoAberturaAgendaEnum.JanelaMovel, null, null, null, 14);
        var semLimite = new AberturaAgenda.Configuracao(ModoAberturaAgendaEnum.SempreAberta, null, null, null, null);
        var agora = new DateTime(2026, 12, 23, 22, 0, 0);

        Assert.Equal(new DateTime(2027, 1, 6), AberturaAgenda.UltimoDiaLiberado(janela, agora));
        Assert.Null(AberturaAgenda.ProximaAbertura(janela, agora));
        Assert.Null(AberturaAgenda.UltimoDiaLiberado(semLimite, agora));
    }

    [Fact]
    public void Descrever_EMensagemForaDaAgendaFalamEmPortugues()
    {
        Assert.Equal("Abre domingo às 08:00, liberando até sábado", AberturaAgenda.Descrever(DomingoAteSabado));
        Assert.Equal(
            "A agenda de Carlos está aberta até sábado, 26/12. Os próximos horários abrem domingo, 27/12 às 08:00.",
            AberturaAgenda.MensagemForaDaAgenda("Carlos", DomingoAteSabado, new DateTime(2026, 12, 23, 10, 0, 0)));
        Assert.Equal(
            "A agenda de Carlos ainda não foi aberta. Os próximos horários abrem domingo, 27/12 às 08:00.",
            AberturaAgenda.MensagemForaDaAgenda("Carlos", DomingoAteSabado, new DateTime(2026, 12, 27, 7, 0, 0)));
    }

    [Theory]
    [InlineData(1, null, null, 6, null)]
    [InlineData(1, 0, "08:00", 7, null)]
    [InlineData(2, null, null, null, 0)]
    [InlineData(2, null, null, null, 181)]
    [InlineData(9, null, null, null, null)]
    public void Validar_RecusaConfiguracaoIncompletaOuForaDoLimite(int modo, int? diaAbertura, string? hora, int? ultimoDia, int? diasJanela)
    {
        var request = new ConfigurarAgendaRequestDTO
        {
            Modo = modo,
            DiaAbertura = diaAbertura,
            HoraAbertura = hora is null ? null : TimeSpan.Parse(hora),
            UltimoDia = ultimoDia,
            DiasJanela = diasJanela
        };

        Assert.Throws<RegraNegocioException>(() => AberturaAgenda.Validar(request));
    }

    [Fact]
    public void Validar_DescartaCamposQueNaoSaoDoModo()
    {
        var configuracao = AberturaAgenda.Validar(new ConfigurarAgendaRequestDTO
        {
            Modo = (int)ModoAberturaAgendaEnum.JanelaMovel,
            DiaAbertura = 0,
            HoraAbertura = TimeSpan.FromHours(8),
            DiasJanela = 7
        });

        Assert.Equal(new AberturaAgenda.Configuracao(ModoAberturaAgendaEnum.JanelaMovel, null, null, null, 7), configuracao);
    }
}
