using App.Domain.Interfaces.Application;

namespace App.Api.Workers;

// Agenda a rotina semanal dos horários fixos (todo domingo às 22h). A regra fica no
// AgendamentosService.GerarAgendamentosFixosDaProximaSemana; aqui só o agendamento e o scope.
public class AgendadorFixoWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AgendadorFixoWorker> _logger;

    public AgendadorFixoWorker(IServiceScopeFactory scopeFactory, ILogger<AgendadorFixoWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var agora = DateTime.Now;

                // Executa todo domingo às 22h
                if (agora is { DayOfWeek: DayOfWeek.Sunday, Hour: 22 })
                {
                    _logger.LogInformation("Iniciando rotina de agendamentos fixos...");
                    ProcessarAgendamentosFixos();

                    await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
                }
                else
                {
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao executar rotina de agendamentos fixos. Nova tentativa em 5 minutos.");
                RegistrarErro(ex);
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
    }

    private void ProcessarAgendamentosFixos()
    {
        using var scope = _scopeFactory.CreateScope();
        var agendamentosService = scope.ServiceProvider.GetRequiredService<IAgendamentosService>();

        var criados = agendamentosService.GerarAgendamentosFixosDaProximaSemana();

        _logger.LogInformation("Rotina de agendamentos fixos concluída: {Criados} agendamento(s) criado(s).", criados);
    }

    private void RegistrarErro(Exception ex)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            scope.ServiceProvider.GetRequiredService<ILogErroService>().RegistrarInterno(ex);
        }
        catch (Exception)
        {
            // O registro do erro nunca pode derrubar o worker.
        }
    }
}
