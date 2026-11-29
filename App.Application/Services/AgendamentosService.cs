using App.Common;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repository;

namespace App.Application.Services;

public class AgendamentosService : IAgendamentosService
{
    private static readonly TimeSpan IntervaloMinimoEntreHorarios = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan HorarioAberturaPadrao = TimeSpan.FromHours(9);
    private static readonly TimeSpan HorarioFechamentoPadrao = TimeSpan.FromHours(18);
    private const int EscopoLockTelefoneCliente = 2;

    private readonly IRepositoryBase<Agendamentos> _agendamentoRepository;
    private readonly IRepositoryBase<Servicos> _servicoRepository;
    private readonly IRepositoryBase<Clientes> _clienteRepository;
    private readonly IRepositoryBase<Usuarios> _usuarioRepository;
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepository;
    private readonly IRepositoryBase<Parametros> _parametrosRepository;
    private readonly IRepositoryBase<FolgasFeriados> _folgaFeriadoRepository;
    private readonly IUnitOfWork _unitOfWork;

    public AgendamentosService(
        IRepositoryBase<Agendamentos> agendamentoRepository,
        IRepositoryBase<Servicos> servicoRepository,
        IRepositoryBase<Clientes> clienteRepository,
        IRepositoryBase<Usuarios> usuarioRepository,
        IRepositoryBase<Funcionarios> funcionarioRepository,
        IRepositoryBase<Parametros> parametrosRepository,
        IRepositoryBase<FolgasFeriados> folgaFeriadoRepository,
        IUnitOfWork unitOfWork)
    {
        _agendamentoRepository = agendamentoRepository;
        _servicoRepository = servicoRepository;
        _clienteRepository = clienteRepository;
        _usuarioRepository = usuarioRepository;
        _funcionarioRepository = funcionarioRepository;
        _parametrosRepository = parametrosRepository;
        _folgaFeriadoRepository = folgaFeriadoRepository;
        _unitOfWork = unitOfWork;
    }

    public IEnumerable<object> Listar()
    {
        return _agendamentoRepository
            .Query(x => true)
            .OrderByDescending(x => x.DataAgendamento)
            .ThenBy(x => x.HorarioAgendamento)
            .Select(x => new
            {
                x.Id,
                x.DataAgendamento,
                x.HorarioAgendamento,
                x.StatusAgendamento,
                x.Observacao,
                x.FuncionarioId,
                Clientes = new
                {
                    x.Clientes.Nome,
                    x.Clientes.NumeroTelefone,
                    FotoPerfil = x.Clientes.Usuario != null ? x.Clientes.Usuario.FotoPerfil : null
                },
                Servicos = new { x.Servicos.Nome, x.Servicos.Duracao, x.Servicos.Valor },
                Funcionario = x.Funcionario != null ? new { x.Funcionario.Usuario.Nome } : null
            })
            .ToList();
    }

    public IEnumerable<AgendamentoDashboardDiaDTO> ObterDashboardUltimos7Dias(int? funcionarioId)
    {
        var hoje = DateTime.Today;
        var inicio = hoje.AddDays(-6);

        var datasCriacao = _agendamentoRepository
            .Query(x => x.DataCriacao.Date >= inicio
                        && x.DataCriacao.Date <= hoje
                        && x.StatusAgendamento != StatusAgendamentoEnum.Cancelado
                        && (funcionarioId == null || x.FuncionarioId == funcionarioId))
            .Select(x => x.DataCriacao.Date)
            .ToList();

        var contagemPorDia = datasCriacao
            .GroupBy(x => x)
            .ToDictionary(g => g.Key, g => g.Count());

        return Enumerable.Range(0, 7)
            .Select(offset => inicio.AddDays(offset))
            .Select(dia => new AgendamentoDashboardDiaDTO
            {
                Data = dia,
                Quantidade = contagemPorDia.GetValueOrDefault(dia, 0)
            })
            .ToList();
    }

    public IEnumerable<string> ListarHorariosDisponiveis(DateTime data, int servicoId, int funcionarioId)
    {
        if (data.Date < DateTime.Today)
        {
            return [];
        }

        var servico = _servicoRepository.Query(x => x.Id == servicoId).FirstOrDefault()
                      ?? throw new InvalidOperationException("Serviço não encontrado.");

        if (!servico.Ativo)
        {
            throw new InvalidOperationException("O serviço selecionado não está disponível.");
        }

        var funcionarioAtivo = _funcionarioRepository.Query(x => x.Id == funcionarioId && x.Ativo).Any();
        if (!funcionarioAtivo)
        {
            throw new InvalidOperationException("Funcionário não encontrado ou inativo.");
        }

        var expediente = ObterExpediente();

        if (!DiaDisponivelParaAgendamento(data, expediente.DiasFuncionamento) || DataEstaBloqueada(data))
        {
            return [];
        }

        var dataSelecionada = data.Date;

        var agendamentosDoDia = _agendamentoRepository
            .Query(x => x.DataAgendamento.Date == dataSelecionada
                        && x.FuncionarioId == funcionarioId
                        && x.StatusAgendamento != StatusAgendamentoEnum.Cancelado)
            .Select(x => new { Inicio = x.HorarioAgendamento, x.Servicos.Duracao })
            .ToList();

        var horariosDisponiveis = new List<string>();
        var horarioAtual = expediente.Abertura;

        if (dataSelecionada == DateTime.Today)
        {
            var horaAtual = DateTime.Now.TimeOfDay;
            while (horarioAtual <= horaAtual)
            {
                horarioAtual += IntervaloMinimoEntreHorarios;
            }
        }

        while (horarioAtual + servico.Duracao <= expediente.Fechamento)
        {
            var horarioFinal = horarioAtual + servico.Duracao;

            var conflita = agendamentosDoDia.Any(x => horarioAtual < x.Inicio + x.Duracao && horarioFinal > x.Inicio);

            if (!conflita)
            {
                horariosDisponiveis.Add(horarioAtual.ToString(@"hh\:mm"));
            }

            horarioAtual += IntervaloMinimoEntreHorarios;
        }

        return horariosDisponiveis;
    }

    public void Incluir(CriarAgendamentoRequest request)
    {
        var telefoneNormalizado = TextoHelper.NormalizarTelefone(request.NumeroTelefoneCliente);
        if (string.IsNullOrWhiteSpace(telefoneNormalizado) || telefoneNormalizado.Length < 10 || telefoneNormalizado.Length > 15)
        {
            throw new InvalidOperationException("Informe um telefone válido com DDD.");
        }

        var objetoAgendamentoManual = new CriarAgendamentoManualRequestDTO
        {
            NomeCliente = request.NomeCliente,
            NumeroTelefoneCliente = telefoneNormalizado,
            ServicoId = request.ServicoId,
            FuncionarioId = request.FuncionarioId,
            DataAgendamento = request.DataAgendamento,
            HorarioAgendamento = request.HorarioAgendamento,
            Observacao = request.Observacao
        };

        IncluirInterno(objetoAgendamentoManual, aprovarAutomaticamente: false);
    }

    public void IncluirManual(CriarAgendamentoManualRequestDTO requestDto)
        => IncluirInterno(requestDto, aprovarAutomaticamente: true);

    public string AprovarSolicitacao(int id)
    {
        var dados = _agendamentoRepository
            .Query(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.StatusAgendamento,
                x.DataAgendamento,
                x.HorarioAgendamento,
                NomeCliente = x.Clientes.Nome,
                NumeroTelefoneCliente = x.Clientes.NumeroTelefone,
                NomeServico = x.Servicos.Nome
            })
            .FirstOrDefault() ?? throw new InvalidOperationException("Solicitação de agendamento não encontrada.");

        if (dados.StatusAgendamento == StatusAgendamentoEnum.Cancelado)
        {
            throw new InvalidOperationException("Não é possível aprovar um agendamento cancelado.");
        }

        var telefone = TextoHelper.NormalizarTelefone(dados.NumeroTelefoneCliente);
        if (string.IsNullOrWhiteSpace(telefone))
        {
            throw new InvalidOperationException("Este cliente não possui telefone para envio no WhatsApp.");
        }

        if (dados.StatusAgendamento != StatusAgendamentoEnum.Aprovado)
        {
            var agendamento = _agendamentoRepository.FindById(id)
                              ?? throw new InvalidOperationException("Solicitação de agendamento não encontrada.");
            agendamento.StatusAgendamento = StatusAgendamentoEnum.Aprovado;
            _agendamentoRepository.Update(agendamento);
        }

        var mensagem = MontarMensagemConfirmacao(dados.NomeCliente, dados.NomeServico, dados.DataAgendamento, dados.HorarioAgendamento);

        return $"https://wa.me/{telefone}?text={Uri.EscapeDataString(mensagem)}";
    }

    public void Cancelar(int id)
    {
        var agendamento = _agendamentoRepository.FindById(id)
                          ?? throw new InvalidOperationException("Agendamento não encontrado.");

        if (agendamento.StatusAgendamento == StatusAgendamentoEnum.Cancelado)
        {
            throw new InvalidOperationException("Este agendamento já está cancelado.");
        }

        agendamento.StatusAgendamento = StatusAgendamentoEnum.Cancelado;
        _agendamentoRepository.Update(agendamento);
    }

    private (TimeSpan Abertura, TimeSpan Fechamento, DiasFuncionamentoEnum DiasFuncionamento) ObterExpediente()
    {
        var parametros = _parametrosRepository
            .Query(x => true)
            .Select(x => new
            {
                x.HorarioAbertura,
                x.HorarioFechamento,
                x.DiasFuncionamento
            })
            .FirstOrDefault();

        return parametros is null
            ? (HorarioAberturaPadrao, HorarioFechamentoPadrao, DiasFuncionamentoEnum.AteSabado)
            : (parametros.HorarioAbertura, parametros.HorarioFechamento ?? HorarioFechamentoPadrao, parametros.DiasFuncionamento);
    }

    private static bool DiaDisponivelParaAgendamento(DateTime data, DiasFuncionamentoEnum diasFuncionamento)
        => diasFuncionamento switch
        {
            DiasFuncionamentoEnum.DiasUteis => data.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday,
            DiasFuncionamentoEnum.AteSabado => data.DayOfWeek is not DayOfWeek.Sunday,
            DiasFuncionamentoEnum.TodoDia => true,
            _ => false
        };

    private void IncluirInterno(CriarAgendamentoManualRequestDTO requestDto, bool aprovarAutomaticamente)
    {
        if (string.IsNullOrWhiteSpace(requestDto.NomeCliente))
        {
            throw new InvalidOperationException("Informe o nome do cliente.");
        }

        var nomeCliente = requestDto.NomeCliente.Trim();
        if (nomeCliente.Length > 100)
        {
            throw new InvalidOperationException("O nome do cliente deve ter no máximo 100 caracteres.");
        }

        if (!string.IsNullOrWhiteSpace(requestDto.Observacao) && requestDto.Observacao.Trim().Length > 500)
        {
            throw new InvalidOperationException("A observação deve ter no máximo 500 caracteres.");
        }

        if (requestDto.DataAgendamento.Date < DateTime.Today)
        {
            throw new InvalidOperationException("Não é possível agendar em datas passadas.");
        }

        if (requestDto.HorarioAgendamento < TimeSpan.Zero || requestDto.HorarioAgendamento >= TimeSpan.FromDays(1))
        {
            throw new InvalidOperationException("Horário de agendamento inválido.");
        }

        var numeroTelefone = TextoHelper.NormalizarTelefone(requestDto.NumeroTelefoneCliente);
        if (!string.IsNullOrWhiteSpace(requestDto.NumeroTelefoneCliente)
            && (string.IsNullOrWhiteSpace(numeroTelefone) || numeroTelefone.Length < 10 || numeroTelefone.Length > 15))
        {
            throw new InvalidOperationException("Informe um telefone válido com DDD.");
        }

        // Transação + advisory lock por (profissional, dia) para impedir duplo agendamento concorrente
        _unitOfWork.ExecuteInTransaction(() =>
        {
            _unitOfWork.AcquireBookingLock(requestDto.FuncionarioId, requestDto.DataAgendamento);

            if (!string.IsNullOrWhiteSpace(numeroTelefone))
            {
                _unitOfWork.AcquireKeyLock(EscopoLockTelefoneCliente, $"phone:{numeroTelefone}");
            }

            if (DataEstaBloqueada(requestDto.DataAgendamento))
            {
                throw new InvalidOperationException("A data selecionada está bloqueada por folga ou feriado.");
            }

            var horarioSolicitado = requestDto.HorarioAgendamento.ToString(@"hh\:mm");
            var horariosDisponiveis = ListarHorariosDisponiveis(requestDto.DataAgendamento, requestDto.ServicoId, requestDto.FuncionarioId);

            if (!horariosDisponiveis.Contains(horarioSolicitado))
            {
                throw new InvalidOperationException("O horário selecionado não está mais disponível.");
            }

            var servico = _servicoRepository.FindById(requestDto.ServicoId)
                          ?? throw new InvalidOperationException("Serviço não encontrado.");

            if (!servico.Ativo)
            {
                throw new InvalidOperationException("O serviço selecionado não está disponível.");
            }

            var cliente = BuscarOuCriarCliente(nomeCliente, numeroTelefone, permitirAtualizarNomeVinculado: aprovarAutomaticamente);

            var novoAgendamento = new Agendamentos
            {
                Clientes = cliente,
                Servicos = servico,
                FuncionarioId = requestDto.FuncionarioId,
                DataAgendamento = requestDto.DataAgendamento.Date,
                HorarioAgendamento = requestDto.HorarioAgendamento,
                Observacao = string.IsNullOrWhiteSpace(requestDto.Observacao) ? null : requestDto.Observacao.Trim(),
                StatusAgendamento = aprovarAutomaticamente ? StatusAgendamentoEnum.Aprovado : StatusAgendamentoEnum.Pendente,
                FoiPago = false,
                DataCriacao = DateTime.Now
            };

            _agendamentoRepository.Insert(novoAgendamento);
        });
    }

    private Clientes BuscarOuCriarCliente(string nome, string? telefone, bool permitirAtualizarNomeVinculado)
    {
        int? clienteExistenteId = null;

        if (!string.IsNullOrWhiteSpace(telefone))
        {
            clienteExistenteId = _clienteRepository
                .Query(x => x.NumeroTelefone == telefone)
                .OrderByDescending(x => x.DataCriacao)
                .Select(x => (int?)x.Id)
                .FirstOrDefault();
        }

        var usuarioVinculadoId = string.IsNullOrWhiteSpace(telefone)
            ? null
            : _usuarioRepository
                .Query(x => x.NumeroTelefone == telefone)
                .Select(x => (int?)x.Id)
                .FirstOrDefault();

        if (clienteExistenteId is null && usuarioVinculadoId is not null)
        {
            clienteExistenteId = _clienteRepository
                .Query(x => x.UsuarioId == usuarioVinculadoId)
                .Select(x => (int?)x.Id)
                .FirstOrDefault();
        }

        if (clienteExistenteId is null)
        {
            var novoCliente = new Clientes
            {
                Nome = nome,
                NumeroTelefone = telefone,
                UsuarioId = usuarioVinculadoId,
                DataCriacao = DateTime.Now
            };

            _clienteRepository.Insert(novoCliente);
            return novoCliente;
        }

        var cliente = _clienteRepository.FindById(clienteExistenteId.Value)
                      ?? throw new InvalidOperationException("Cliente não encontrado.");

        // Não sobrescreve o nome de um usuário cadastrado por uma solicitação anônima com o mesmo telefone
        if (cliente.UsuarioId is null || permitirAtualizarNomeVinculado)
        {
            cliente.Nome = nome;
        }

        cliente.NumeroTelefone = telefone ?? cliente.NumeroTelefone;

        if (cliente.UsuarioId is null && usuarioVinculadoId is not null)
        {
            var usuarioJaVinculadoOutroCliente = _clienteRepository
                .Query(x => x.UsuarioId == usuarioVinculadoId && x.Id != cliente.Id)
                .Any();

            if (!usuarioJaVinculadoOutroCliente)
            {
                cliente.UsuarioId = usuarioVinculadoId;
            }
        }

        _clienteRepository.Update(cliente);
        return cliente;
    }

    private bool DataEstaBloqueada(DateTime data)
    {
        var dataSelecionada = data.Date;
        var proximoDia = dataSelecionada.AddDays(1);

        return _folgaFeriadoRepository
            .Query(x => x.Data >= dataSelecionada && x.Data < proximoDia)
            .Any();
    }

    private static string MontarMensagemConfirmacao(string nomeCliente, string nomeServico, DateTime dataAgendamento, TimeSpan horarioAgendamento)
    {
        var nome = string.IsNullOrWhiteSpace(nomeCliente) ? "cliente" : nomeCliente.Trim();
        var servico = string.IsNullOrWhiteSpace(nomeServico) ? "serviço" : nomeServico.Trim();
        var data = dataAgendamento.ToString("dd/MM/yyyy");
        var horario = horarioAgendamento.ToString(@"hh\:mm");

        return $"Olá, {nome}! Sua solicitação foi aprovada. Seu horário para {servico} foi confirmado para {data} às {horario}.";
    }
}
