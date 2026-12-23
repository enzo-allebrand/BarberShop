using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class ServicosService : IServicosService
{
    private readonly IRepositoryBase<Servicos> _servicoRepository;
    private readonly ILogService _logService;

    public ServicosService(IRepositoryBase<Servicos> servicoRepository, ILogService logService)
    {
        _servicoRepository = servicoRepository;
        _logService = logService;
    }

    public List<ServicoResponseDTO> ListarAtivos()
        => Projetar(_servicoRepository.Query(x => x.Ativo));

    public List<ServicoResponseDTO> ListarTodos()
        => Projetar(_servicoRepository.Query(x => true));

    public void Incluir(CriarServicoRequestDTO request, AuthData auth, string? ip)
    {
        if (string.IsNullOrWhiteSpace(request.Nome))
        {
            throw new RegraNegocioException("O nome do serviço é obrigatório.");
        }

        var nome = request.Nome.Trim();
        if (nome.Length > 100)
        {
            throw new RegraNegocioException("O nome do serviço deve ter no máximo 100 caracteres.");
        }

        if (!string.IsNullOrWhiteSpace(request.Descricao) && request.Descricao.Trim().Length > 300)
        {
            throw new RegraNegocioException("A descrição deve ter no máximo 300 caracteres.");
        }

        if (request.Duracao < TimeSpan.FromMinutes(5) || request.Duracao > TimeSpan.FromHours(8))
        {
            throw new RegraNegocioException("A duração do serviço deve estar entre 5 minutos e 8 horas.");
        }

        if (request.Valor <= 0 || request.Valor > 100_000m)
        {
            throw new RegraNegocioException("Informe um valor válido maior que zero.");
        }

        var servico = new Servicos
        {
            Nome = nome,
            Descricao = string.IsNullOrWhiteSpace(request.Descricao) ? null : request.Descricao.Trim(),
            Duracao = request.Duracao,
            Valor = request.Valor,
            DataCriacao = DateTime.Now,
            Ativo = true
        };

        _servicoRepository.Insert(servico);

        _logService.InsereLog(auth, $"Cadastrou o serviço {servico.Id} ({servico.Nome}).", ip);
    }

    public void AlterarStatus(int id, bool ativo, AuthData auth, string? ip)
    {
        var servico = _servicoRepository.FindById(id)
                      ?? throw new RegraNegocioException("Serviço não encontrado.");

        servico.Ativo = ativo;
        _servicoRepository.Update(servico);

        _logService.InsereLog(auth, $"{(ativo ? "Ativou" : "Desativou")} o serviço {servico.Id} ({servico.Nome}).", ip);
    }

    private static List<ServicoResponseDTO> Projetar(IQueryable<Servicos> query)
        => query
            .OrderBy(x => x.Nome)
            .Select(x => new ServicoResponseDTO
            {
                Id = x.Id,
                Nome = x.Nome,
                Descricao = x.Descricao,
                Duracao = x.Duracao,
                Valor = x.Valor,
                Ativo = x.Ativo
            })
            .ToList();
}
