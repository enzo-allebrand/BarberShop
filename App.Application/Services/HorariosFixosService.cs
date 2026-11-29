using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace App.Application.Services;

public class HorariosFixosService : IHorariosFixosService
{
    private readonly IRepositoryBase<HorariosFixos> _horariosFixosRepository;
    private readonly IRepositoryBase<Usuarios> _usuariosRepository;
    private readonly IRepositoryBase<Servicos> _servicosRepository;

    public HorariosFixosService(
        IRepositoryBase<HorariosFixos> horariosFixosRepository,
        IRepositoryBase<Usuarios> usuariosRepository,
        IRepositoryBase<Servicos> servicosRepository)
    {
        _horariosFixosRepository = horariosFixosRepository;
        _usuariosRepository = usuariosRepository;
        _servicosRepository = servicosRepository;
    }

    public IEnumerable<HorarioFixoResponseDTO> ListarPorUsuario(int usuarioId)
    {
        return _horariosFixosRepository.Query(h => h.UsuarioId == usuarioId)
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

    public void Incluir(int usuarioAutenticadoId, IncluirHorarioFixoRequestDTO request)
    {
        if (request.RepetirACadaSemanas < 1 || request.RepetirACadaSemanas > 52)
        {
            throw new InvalidOperationException("Informe a frequência entre 1 e 52 semanas.");
        }

        if (!Enum.IsDefined(typeof(DayOfWeek), request.DiaDaSemana))
        {
            throw new InvalidOperationException("Dia da semana inválido.");
        }

        if (request.Horario < TimeSpan.Zero || request.Horario >= TimeSpan.FromDays(1))
        {
            throw new InvalidOperationException("Informe um horário válido.");
        }

        _ = _usuariosRepository.FindById(usuarioAutenticadoId)
            ?? throw new InvalidOperationException("Usuário não encontrado.");

        var servico = _servicosRepository.FindById(request.ServicoId)
                      ?? throw new InvalidOperationException("Serviço não encontrado.");

        if (!servico.Ativo)
        {
            throw new InvalidOperationException("O serviço selecionado não está disponível.");
        }

        var jaExiste = _horariosFixosRepository
            .Query(h => h.UsuarioId == usuarioAutenticadoId
                        && h.ServicoId == request.ServicoId
                        && h.DiaDaSemana == request.DiaDaSemana
                        && h.Horario == request.Horario)
            .Any();

        if (jaExiste)
        {
            throw new InvalidOperationException("Você já possui um horário fixo cadastrado para esse dia e horário.");
        }

        var novo = new HorariosFixos
        {
            UsuarioId = usuarioAutenticadoId,
            ServicoId = request.ServicoId,
            DiaDaSemana = request.DiaDaSemana,
            Horario = request.Horario,
            RepetirACadaSemanas = request.RepetirACadaSemanas,
            DataCriacao = DateTime.Now
        };

        _horariosFixosRepository.Insert(novo);
    }

    public void Excluir(int id, int usuarioAutenticadoId, bool isAdmin)
    {
        var horario = _horariosFixosRepository.FindById(id)
                      ?? throw new InvalidOperationException("Horário fixo não encontrado.");

        if (!isAdmin && horario.UsuarioId != usuarioAutenticadoId)
        {
            // Retorna mensagem genérica de não encontrado para evitar enumeração de IDs (IDOR)
            throw new InvalidOperationException("Horário fixo não encontrado.");
        }

        _horariosFixosRepository.Remove(horario);
    }
}
