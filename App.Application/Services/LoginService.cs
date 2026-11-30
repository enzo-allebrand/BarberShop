using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

// Entrada no sistema: valida credenciais e devolve o AuthData para a controller emitir o token.
public class LoginService : ILoginService
{
    private const string MensagemCredenciaisInvalidas = "Usuário ou senha inválidos.";

    private readonly IRepositoryBase<Usuarios> _usuarioRepository;
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepository;
    private readonly ILogService _logService;

    public LoginService(
        IRepositoryBase<Usuarios> usuarioRepository,
        IRepositoryBase<Funcionarios> funcionarioRepository,
        ILogService logService)
    {
        _usuarioRepository = usuarioRepository;
        _funcionarioRepository = funcionarioRepository;
        _logService = logService;
    }

    public LoginResultadoDTO Logar(LoginUsuarioRequestDTO request, string? ip)
    {
        var resultado = Autenticar(request, ip);
        _logService.InsereLog(resultado.Auth, "Login realizado.", ip);
        return resultado;
    }

    public LoginResultadoDTO LogarAdmin(LoginUsuarioRequestDTO request, string? ip)
    {
        var resultado = Autenticar(request, ip);

        if (!resultado.Auth.EhAdministrador)
        {
            _logService.InsereLog(resultado.Auth, "Acesso ao painel administrativo recusado: usuário sem permissão.", ip);
            throw new AcessoNegadoException("Usuário sem permissão para acessar o painel administrativo.");
        }

        _logService.InsereLog(resultado.Auth, "Login no painel administrativo realizado.", ip);
        return resultado;
    }

    private LoginResultadoDTO Autenticar(LoginUsuarioRequestDTO request, string? ip)
    {
        if (string.IsNullOrWhiteSpace(request.Usuario) || string.IsNullOrWhiteSpace(request.Senha))
        {
            throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);
        }

        var nomeNormalizado = request.Usuario.Trim().ToLowerInvariant();
        var senhaPlana = request.Senha.Trim();

        var usuario = _usuarioRepository
            .Query(x => x.Nome.ToLower() == nomeNormalizado)
            .FirstOrDefault();

        if (usuario is null)
        {
            throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);
        }

        if (!Criptografia.VerificarHash(senhaPlana, usuario.Senha, out var precisaAtualizarHash))
        {
            _logService.InsereLog(null, "Login recusado: senha inválida.", ip, usuarioAlvoId: usuario.Id);
            throw new NaoAutenticadoException(MensagemCredenciaisInvalidas);
        }

        var funcionario = _funcionarioRepository.Query(x => x.UsuarioId == usuario.Id).FirstOrDefault();
        if (funcionario is { Ativo: false })
        {
            _logService.InsereLog(null, "Login recusado: usuário inativo.", ip, usuarioAlvoId: usuario.Id);
            throw new NaoAutenticadoException("Usuário inativo.");
        }

        if (precisaAtualizarHash)
        {
            var entidadeRastreada = _usuarioRepository.FindById(usuario.Id);
            if (entidadeRastreada is not null)
            {
                entidadeRastreada.Senha = Criptografia.GeraHash(senhaPlana);
                _usuarioRepository.Update(entidadeRastreada);
            }
        }

        return new LoginResultadoDTO
        {
            Auth = new AuthData(usuario.Id, usuario.IsAdmin ? TipoUsuario.Administrador : TipoUsuario.Cliente),
            Usuario = UsuariosService.MapearUsuarioAutenticado(usuario)
        };
    }
}
