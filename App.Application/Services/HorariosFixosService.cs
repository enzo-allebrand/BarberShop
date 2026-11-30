using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Application.Services;

public class HorariosFixosService : IHorariosFixosService
{
    private readonly IRepositoryBase<HorariosFixos> _horariosFixosRepository;
    private readonly IRepositoryBase<Usuarios> _usuariosRepository;
    private readonly IRepositoryBase<Servicos> _servicosRepository;
    private readonly ILogService _logService;

    public HorariosFixosService(
        IRepositoryBase<HorariosFixos> horariosFixosRepository,
        IRepositoryBase<Usuarios> usuariosRepository,
        IRepositoryBase<Servicos> servicosRepository,
        ILogService logService)
    {
        _horariosFixosRepository = horariosFixosRepository;
        _usuariosRepository = usuariosRepository;
        _servicosRepository = servicosRepository;
        _logService = logService;
    }

    public IEnumerable<HorarioFixoResponseDTO> ListarPorUsuario(AuthData auth)
    {
        return _horariosFixosRepository.Query(h => h.UsuarioId == auth.IdUsuario)
            .Include(h => h.Servico)
            .OrderBy(h => h.DiaDaSemana)
            .ThenBy(h => h.Horario)
            .Select(h => new HorarioFixoResponseDTO
            {
                Id = h.Id,
                DiaDaSemana = (int)h.DiaDaSemana,
                Horario = h.Horario.ToString(@"hh\:mm"),
                RepetirACadaSemanas = h.RepetirACadaSemanas,
                Servico = h.Servico.Nome
            })
            .ToList();
    }

    public void Incluir(IncluirHorarioFixoRequestDTO request, AuthData auth, string? ip)
    {
        if (request.RepetirACadaSemanas < 1 || request.RepetirACadaSemanas > 52)
        {
            throw new RegraNegocioException("Informe a frequência entre 1 e 52 semanas.");
        }

        if (!Enum.IsDefined(typeof(DayOfWeek), request.DiaDaSemana))
        {
            throw new RegraNegocioException("Dia da semana inválido.");
        }

        if (request.Horario < TimeSpan.Zero || request.Horario >= TimeSpan.FromDays(1))
        {
            throw new RegraNegocioException("Informe um horário válido.");
        }

        _ = _usuariosRepository.FindById(auth.IdUsuario)
            ?? throw new RegraNegocioException("Usuário não encontrado.");

        var servico = _servicosRepository.FindById(request.ServicoId)
                      ?? throw new RegraNegocioException("Serviço não encontrado.");

        if (!servico.Ativo)
        {
            throw new RegraNegocioException("O serviço selecionado não está disponível.");
        }

        var jaExiste = _horariosFixosRepository
            .Query(h => h.UsuarioId == auth.IdUsuario
                        && h.ServicoId == request.ServicoId
                        && h.DiaDaSemana == request.DiaDaSemana
                        && h.Horario == request.Horario)
            .Any();

        if (jaExiste)
        {
            throw new RegraNegocioException("Você já possui um horário fixo cadastrado para esse dia e horário.");
        }

        var novo = new HorariosFixos
        {
            UsuarioId = auth.IdUsuario,
            ServicoId = request.ServicoId,
            DiaDaSemana = request.DiaDaSemana,
            Horario = request.Horario,
            RepetirACadaSemanas = request.RepetirACadaSemanas,
            DataCriacao = DateTime.Now
        };

        _horariosFixosRepository.Insert(novo);

        _logService.InsereLog(auth, $"Incluiu o horário fixo {novo.Id} ({servico.Nome}, dia {(int)novo.DiaDaSemana} às {novo.Horario.ToString(@"hh\:mm")}, a cada {novo.RepetirACadaSemanas} semana(s)).", ip);
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        var horario = _horariosFixosRepository.FindById(id)
                      ?? throw new RegraNegocioException("Horário fixo não encontrado.");

        if (!auth.EhAdministrador && horario.UsuarioId != auth.IdUsuario)
        {
            // Retorna mensagem genérica de não encontrado para evitar enumeração de IDs (IDOR)
            throw new RegraNegocioException("Horário fixo não encontrado.");
        }

        _horariosFixosRepository.Remove(horario);

        _logService.InsereLog(auth, $"Excluiu o horário fixo {horario.Id}.", ip, usuarioAlvoId: horario.UsuarioId);
    }
}
