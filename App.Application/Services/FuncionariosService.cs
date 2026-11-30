using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;
using Microsoft.EntityFrameworkCore;

namespace App.Application.Services;

public class FuncionariosService : IFuncionariosService
{
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepository;
    private readonly IUsuariosService _usuariosService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public FuncionariosService(
        IRepositoryBase<Funcionarios> funcionarioRepository,
        IUsuariosService usuariosService,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _funcionarioRepository = funcionarioRepository;
        _usuariosService = usuariosService;
        _unitOfWork = unitOfWork;
        _logService = logService;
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

    public void Cadastrar(CadastrarFuncionarioRequestDTO request, AuthData auth, string? ip)
    {
        var funcionario = _unitOfWork.ExecuteInTransaction(() =>
        {
            var usuarioId = _usuariosService.CadastrarComoAdmin(request.Nome, request.NumeroTelefone, request.Senha);

            var novoFuncionario = new Funcionarios
            {
                UsuarioId = usuarioId,
                Ativo = true,
                DataCriacao = DateTime.Now
            };

            _funcionarioRepository.Insert(novoFuncionario);
            return novoFuncionario;
        });

        _logService.InsereLog(auth, $"Cadastrou o funcionário {funcionario.Id} ({request.Nome?.Trim()}).", ip, usuarioAlvoId: funcionario.UsuarioId);
    }

    public void AlterarStatus(int id, bool ativo, AuthData auth, string? ip)
    {
        var funcionario = _funcionarioRepository.FindById(id)
                          ?? throw new RegraNegocioException("Funcionário não encontrado.");

        if (!ativo && funcionario.UsuarioId == auth.IdUsuario)
        {
            throw new RegraNegocioException("Você não pode desativar o próprio acesso.");
        }

        funcionario.Ativo = ativo;
        _funcionarioRepository.Update(funcionario);

        _logService.InsereLog(auth, $"{(ativo ? "Ativou" : "Desativou")} o funcionário {funcionario.Id}.", ip, usuarioAlvoId: funcionario.UsuarioId);
    }
}
