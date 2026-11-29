using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repository;

namespace App.Application.Services;

public class ServicosService : IServicosService
{
    private readonly IRepositoryBase<Servicos> _servicoRepository;

    public ServicosService(IRepositoryBase<Servicos> servicoRepository)
    {
        _servicoRepository = servicoRepository;
    }

    public IEnumerable<object> ListarAtivos()
    {
        return _servicoRepository
            .Query(x => x.Ativo)
            .OrderBy(x => x.Nome)
            .Select(x => new
            {
                x.Id,
                x.Nome,
                x.Duracao,
                x.Valor,
                x.Descricao,
                x.Ativo
            })
            .ToList();
    }

    public IEnumerable<object> ListarTodos()
    {
        return _servicoRepository
            .Query(x => true)
            .OrderBy(x => x.Nome)
            .Select(x => new
            {
                x.Id,
                x.Nome,
                x.Duracao,
                x.Valor,
                x.Descricao,
                x.Ativo
            })
            .ToList();
    }

    public void Incluir(CriarServicoRequestDTO request)
    {
        if (string.IsNullOrWhiteSpace(request.Nome))
        {
            throw new InvalidOperationException("O nome do serviço é obrigatório.");
        }

        var nome = request.Nome.Trim();
        if (nome.Length > 100)
        {
            throw new InvalidOperationException("O nome do serviço deve ter no máximo 100 caracteres.");
        }

        if (!string.IsNullOrWhiteSpace(request.Descricao) && request.Descricao.Trim().Length > 300)
        {
            throw new InvalidOperationException("A descrição deve ter no máximo 300 caracteres.");
        }

        if (request.Duracao < TimeSpan.FromMinutes(5) || request.Duracao > TimeSpan.FromHours(8))
        {
            throw new InvalidOperationException("A duração do serviço deve estar entre 5 minutos e 8 horas.");
        }

        if (request.Valor <= 0 || request.Valor > 100_000m)
        {
            throw new InvalidOperationException("Informe um valor válido maior que zero.");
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
    }

    public bool AlterarStatus(int id, bool ativo)
    {
        var servico = _servicoRepository.FindById(id)
                      ?? throw new InvalidOperationException("Serviço não encontrado.");

        servico.Ativo = ativo;
        _servicoRepository.Update(servico);
        return true;
    }
}
