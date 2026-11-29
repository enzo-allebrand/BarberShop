using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repository;
using Microsoft.EntityFrameworkCore;

namespace App.Application.Services;

public class FuncionariosService : IFuncionariosService
{
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepository;
    private readonly IUsuariosService _usuariosService;
    private readonly IUnitOfWork _unitOfWork;

    public FuncionariosService(
        IRepositoryBase<Funcionarios> funcionarioRepository,
        IUsuariosService usuariosService,
        IUnitOfWork unitOfWork)
    {
        _funcionarioRepository = funcionarioRepository;
        _usuariosService = usuariosService;
        _unitOfWork = unitOfWork;
    }

    public IEnumerable<FuncionarioResponseDTO> Listar()
        => _funcionarioRepository
            .Query(x => true)
            .Include(f => f.Usuario)
            .OrderBy(f => f.Usuario.Nome)
            .Select(f => new FuncionarioResponseDTO
            {
                Id = f.Id,
                UsuarioId = f.UsuarioId,
                Nome = f.Usuario.Nome,
                NumeroTelefone = f.Usuario.NumeroTelefone,
                FotoPerfil = f.Usuario.FotoPerfil,
                Ativo = f.Ativo
            })
            .ToList();

    public IEnumerable<FuncionarioPublicoResponseDTO> ListarAtivos()
        => _funcionarioRepository
            .Query(x => x.Ativo)
            .Include(f => f.Usuario)
            .OrderBy(f => f.Usuario.Nome)
            .Select(f => new FuncionarioPublicoResponseDTO
            {
                Id = f.Id,
                Nome = f.Usuario.Nome,
                FotoPerfil = f.Usuario.FotoPerfil
            })
            .ToList();

    public void Cadastrar(CadastrarFuncionarioRequestDTO request)
    {
        _unitOfWork.ExecuteInTransaction(() =>
        {
            var usuarioId = _usuariosService.CadastrarComoAdmin(request.Nome, request.NumeroTelefone, request.Senha);

            var funcionario = new Funcionarios
            {
                UsuarioId = usuarioId,
                Ativo = true,
                DataCriacao = DateTime.Now
            };

            _funcionarioRepository.Insert(funcionario);
        });
    }

    public void AlterarStatus(int id, bool ativo, int usuarioSolicitanteId)
    {
        var funcionario = _funcionarioRepository.FindById(id)
                          ?? throw new InvalidOperationException("Funcionário não encontrado.");

        if (!ativo && funcionario.UsuarioId == usuarioSolicitanteId)
        {
            throw new InvalidOperationException("Você não pode desativar o próprio acesso.");
        }

        funcionario.Ativo = ativo;
        _funcionarioRepository.Update(funcionario);
    }
}
