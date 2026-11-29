using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Repository;
using App.Persistence;
using Microsoft.EntityFrameworkCore;

namespace App.Api.Workers;

public class AgendadorFixoWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<AgendadorFixoWorker> _logger;

    public AgendadorFixoWorker(IServiceProvider serviceProvider, ILogger<AgendadorFixoWorker> logger)
    {
        _serviceProvider = serviceProvider;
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
                    await ProcessarAgendamentosFixos(stoppingToken);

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
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
    }

    private async Task ProcessarAgendamentosFixos(CancellationToken stoppingToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var fixos = await db.HorariosFixos
            .Include(h => h.Usuario)
            .ThenInclude(u => u.Cliente)
            .Include(h => h.Servico)
            .ToListAsync(stoppingToken);

        var funcionariosAtivos = await db.Funcionarios
            .Where(f => f.Ativo)
            .OrderBy(f => f.Id)
            .Select(f => f.Id)
            .ToListAsync(stoppingToken);

        if (funcionariosAtivos.Count == 0)
        {
            _logger.LogWarning("Nenhum funcionário ativo encontrado para processar agendamentos fixos.");
            return;
        }

        var parametros = await db.Parametros
            .AsNoTracking()
            .FirstOrDefaultAsync(stoppingToken);

        var diasFuncionamento = parametros?.DiasFuncionamento ?? DiasFuncionamentoEnum.AteSabado;
        var abertura = parametros?.HorarioAbertura ?? TimeSpan.FromHours(9);
        var fechamento = parametros?.HorarioFechamento ?? TimeSpan.FromHours(18);

        var hoje = DateTime.Today;
        var inicioProximaSemana = hoje.AddDays(1); // Segunda

        foreach (var fixo in fixos)
        {
            if (fixo.RepetirACadaSemanas < 1 || !fixo.Servico.Ativo)
            {
                continue;
            }

            int diasAteProximo = ((int)fixo.DiaDaSemana - (int)inicioProximaSemana.DayOfWeek + 7) % 7;
            var dataAgendamento = inicioProximaSemana.AddDays(diasAteProximo);

            if (!DiaDisponivel(dataAgendamento, diasFuncionamento))
            {
                continue;
            }

            if (fixo.Horario < abertura || fixo.Horario + fixo.Servico.Duracao > fechamento)
            {
                continue;
            }

            var diaSeguinte = dataAgendamento.AddDays(1);
            var bloqueada = await db.FolgasFeriados
                .AnyAsync(f => f.Data >= dataAgendamento && f.Data < diaSeguinte, stoppingToken);

            if (bloqueada)
            {
                continue;
            }

            var semanasPassadas = (dataAgendamento - fixo.DataCriacao.Date).Days / 7;
            if (semanasPassadas < 0 || semanasPassadas % fixo.RepetirACadaSemanas != 0)
            {
                continue;
            }

            // Encontra o primeiro profissional ativo sem conflito de horário sob advisory lock
            foreach (var funcionarioId in funcionariosAtivos)
            {
                var criado = unitOfWork.ExecuteInTransaction(() =>
                {
                    unitOfWork.AcquireBookingLock(funcionarioId, dataAgendamento);

                    var cliente = fixo.Usuario.Cliente;
                    if (cliente is null)
                    {
                        cliente = new Clientes
                        {
                            UsuarioId = fixo.Usuario.Id,
                            Nome = fixo.Usuario.Nome,
                            NumeroTelefone = fixo.Usuario.NumeroTelefone,
                            DataCriacao = DateTime.Now
                        };
                        db.Clientes.Add(cliente);
                        db.SaveChanges();
                        fixo.Usuario.Cliente = cliente;
                    }

                    var jaAgendadoCliente = db.Agendamentos.Any(a =>
                        a.Clientes.Id == cliente.Id
                        && a.DataAgendamento == dataAgendamento
                        && a.HorarioAgendamento == fixo.Horario
                        && a.StatusAgendamento != StatusAgendamentoEnum.Cancelado);

                    if (jaAgendadoCliente)
                    {
                        return true; // Já existe para este cliente, não tenta outros funcionários
                    }

                    var horarioFinal = fixo.Horario + fixo.Servico.Duracao;
                    var agendamentosDia = db.Agendamentos
                        .AsNoTracking()
                        .Where(a => a.DataAgendamento == dataAgendamento
                                    && a.FuncionarioId == funcionarioId
                                    && a.StatusAgendamento != StatusAgendamentoEnum.Cancelado)
                        .Select(a => new { Inicio = a.HorarioAgendamento, a.Servicos.Duracao })
                        .ToList();

                    var conflita = agendamentosDia.Any(a => fixo.Horario < a.Inicio + a.Duracao && horarioFinal > a.Inicio);
                    if (conflita)
                    {
                        return false;
                    }

                    db.Agendamentos.Add(new Agendamentos
                    {
                        Clientes = cliente,
                        Servicos = fixo.Servico,
                        FuncionarioId = funcionarioId,
                        DataAgendamento = dataAgendamento,
                        HorarioAgendamento = fixo.Horario,
                        Observacao = "Agendamento Fixo Automático",
                        StatusAgendamento = StatusAgendamentoEnum.Pendente,
                        FoiPago = false,
                        DataCriacao = DateTime.Now
                    });
                    db.SaveChanges();
                    return true;
                });

                if (criado)
                {
                    break;
                }
            }
        }

        _logger.LogInformation("Rotina de agendamentos fixos concluída.");
    }

    private static bool DiaDisponivel(DateTime data, DiasFuncionamentoEnum diasFuncionamento)
        => diasFuncionamento switch
        {
            DiasFuncionamentoEnum.DiasUteis => data.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday,
            DiasFuncionamentoEnum.AteSabado => data.DayOfWeek is not DayOfWeek.Sunday,
            DiasFuncionamentoEnum.TodoDia => true,
            _ => false
        };
}
