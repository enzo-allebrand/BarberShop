using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class UsuariosService : IUsuariosService
{
    private const int TamanhoMinimoSenha = 6;
    private const int TamanhoMaximoTexto = 100;

    private readonly IRepositoryBase<Usuarios> _usuarioRepository;
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepository;
    private readonly ILogService _logService;

    public UsuariosService(
        IRepositoryBase<Usuarios> usuarioRepository,
        IRepositoryBase<Funcionarios> funcionarioRepository,
        ILogService logService)
    {
        _usuarioRepository = usuarioRepository;
        _funcionarioRepository = funcionarioRepository;
        _logService = logService;
    }

    public void Cadastrar(CadastrarUsuarioRequestDTO requestDto, string? ip)
    {
        var usuario = CriarUsuario(requestDto.Nome, requestDto.NumeroTelefone, requestDto.Senha, isAdmin: false);
        _logService.InsereLog(null, $"Cadastro do usuário {usuario.Id} ({usuario.Nome}).", ip, usuarioAlvoId: usuario.Id);
    }

    // Usado pelo FuncionariosService dentro da transação do cadastro; o log fica a cargo de quem chama.
    public int CadastrarComoAdmin(string nome, string telefone, string senha)
        => CriarUsuario(nome, telefone, senha, isAdmin: true).Id;

    private Usuarios CriarUsuario(string nome, string telefone, string senha, bool isAdmin)
    {
        if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(senha) || string.IsNullOrWhiteSpace(telefone))
        {
            throw new RegraNegocioException("Usuário, telefone e senha são obrigatórios.");
        }

        var nomeNormalizado = nome.Trim();
        var senhaNormalizada = senha.Trim();
        var telefoneNormalizado = TextoHelper.NormalizarTelefone(telefone);

        if (nomeNormalizado.Length > TamanhoMaximoTexto)
        {
            throw new RegraNegocioException($"O nome deve ter no máximo {TamanhoMaximoTexto} caracteres.");
        }

        if (senhaNormalizada.Length < TamanhoMinimoSenha || senhaNormalizada.Length > TamanhoMaximoTexto)
        {
            throw new RegraNegocioException($"A senha deve ter entre {TamanhoMinimoSenha} e {TamanhoMaximoTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(telefoneNormalizado) || telefoneNormalizado.Length < 10 || telefoneNormalizado.Length > 15)
        {
            throw new RegraNegocioException("Informe um telefone válido com DDD.");
        }

        ValidarDadosUnicos(nomeNormalizado, telefoneNormalizado, idParaIgnorar: null);

        var novoUsuario = new Usuarios
        {
            Nome = nomeNormalizado,
            Senha = Criptografia.GeraHash(senhaNormalizada),
            NumeroTelefone = telefoneNormalizado,
            DataCriacao = DateTime.Now,
            IsAdmin = isAdmin
        };

        _usuarioRepository.Insert(novoUsuario);
        return novoUsuario;
    }

    public UsuarioAutenticadoResponseDTO ObterPerfil(AuthData auth)
    {
        var usuario = _usuarioRepository.Query(x => x.Id == auth.IdUsuario).FirstOrDefault()
                      ?? throw new NaoAutenticadoException("Sessão inválida.");

        var funcionario = _funcionarioRepository.Query(x => x.UsuarioId == usuario.Id).FirstOrDefault();
        if (funcionario is { Ativo: false })
        {
            throw new NaoAutenticadoException("Usuário inativo.");
        }

        return MapearUsuarioAutenticado(usuario);
    }

    public void Excluir(int id, AuthData auth, string? ip)
    {
        if (id == auth.IdUsuario)
        {
            throw new RegraNegocioException("Você não pode excluir a própria conta.");
        }

        var usuario = _usuarioRepository.FindById(id)
                      ?? throw new RegraNegocioException("Usuário não encontrado.");

        if (usuario.IsAdmin && !_usuarioRepository.Query(x => x.IsAdmin && x.Id != id).Any())
        {
            throw new RegraNegocioException("Não é possível excluir o último administrador do sistema.");
        }

        var antes = JsonLog.Serializar(new { usuario.Id, usuario.Nome, usuario.NumeroTelefone, usuario.IsAdmin });

        _usuarioRepository.Remove(usuario);

        _logService.InsereLog(auth, $"Excluiu o usuário {id} ({usuario.Nome}).", ip, usuarioAlvoId: id, antes: antes);
    }

    public void Editar(EditarUsuarioRequestDTO request, AuthData auth, string? ip)
    {
        if (string.IsNullOrWhiteSpace(request.Nome) || string.IsNullOrWhiteSpace(request.NumeroTelefone))
        {
            throw new RegraNegocioException("Nome e telefone são obrigatórios.");
        }

        var usuario = _usuarioRepository.FindById(auth.IdUsuario)
                      ?? throw new RegraNegocioException("Usuário não encontrado.");

        var nomeNormalizado = request.Nome.Trim();
        var telefoneNormalizado = TextoHelper.NormalizarTelefone(request.NumeroTelefone);

        if (nomeNormalizado.Length > TamanhoMaximoTexto)
        {
            throw new RegraNegocioException($"O nome deve ter no máximo {TamanhoMaximoTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(telefoneNormalizado) || telefoneNormalizado.Length < 10 || telefoneNormalizado.Length > 15)
        {
            throw new RegraNegocioException("Informe um telefone válido com DDD.");
        }

        ValidarDadosUnicos(nomeNormalizado, telefoneNormalizado, idParaIgnorar: usuario.Id);

        var antes = JsonLog.Serializar(new { usuario.Nome, usuario.NumeroTelefone });

        usuario.Nome = nomeNormalizado;
        usuario.NumeroTelefone = telefoneNormalizado;

        _usuarioRepository.Update(usuario);

        _logService.InsereLog(auth, "Alterou os próprios dados cadastrais.", ip,
            antes: antes,
            depois: JsonLog.Serializar(new { usuario.Nome, usuario.NumeroTelefone }));
    }

    public string AtualizarFotoPerfil(string nomeArquivo, byte[] conteudo, AuthData auth, string? ip)
    {
        var extensoesPermitidas = new[] { ".png", ".jpg", ".jpeg", ".webp" };
        var extensao = Path.GetExtension(nomeArquivo).ToLowerInvariant();

        if (!extensoesPermitidas.Contains(extensao))
        {
            throw new RegraNegocioException("Formato de imagem inválido. Envie PNG, JPG ou WebP.");
        }

        if (conteudo is null || conteudo.Length == 0)
        {
            throw new RegraNegocioException("Nenhuma imagem foi enviada.");
        }

        if (conteudo.Length > ImagemHelper.TamanhoMaximoBytes)
        {
            throw new RegraNegocioException("A imagem deve ter no máximo 2 MB.");
        }

        if (!ImagemHelper.ValidarAssinaturaImagem(conteudo))
        {
            throw new RegraNegocioException("O arquivo enviado não é uma imagem válida.");
        }

        var usuario = _usuarioRepository.FindById(auth.IdUsuario)
                      ?? throw new RegraNegocioException("Usuário não encontrado.");

        var fotoPerfil = Convert.ToBase64String(conteudo);
        usuario.FotoPerfil = fotoPerfil;
        _usuarioRepository.Update(usuario);

        _logService.InsereLog(auth, "Atualizou a foto de perfil.", ip);

        return fotoPerfil;
    }

    public string? ObterFotoPerfil(int usuarioId)
    {
        var usuario = _usuarioRepository
                          .Query(x => x.Id == usuarioId)
                          .Select(x => new { x.FotoPerfil })
                          .FirstOrDefault()
                      ?? throw new RegraNegocioException("Usuário não encontrado.");

        return usuario.FotoPerfil;
    }

    private void ValidarDadosUnicos(string nome, string telefone, int? idParaIgnorar)
    {
        var idIgnorar = idParaIgnorar ?? 0;

        if (_usuarioRepository.Query(x => x.NumeroTelefone == telefone && x.Id != idIgnorar).Any())
        {
            throw new RegraNegocioException("Já existe um cadastro para esse telefone.");
        }

        var nomeLower = nome.ToLowerInvariant();
        if (_usuarioRepository.Query(x => x.Nome.ToLower() == nomeLower && x.Id != idIgnorar).Any())
        {
            throw new RegraNegocioException("Já existe um cadastro para esse usuário.");
        }
    }

    internal static UsuarioAutenticadoResponseDTO MapearUsuarioAutenticado(Usuarios usuario)
        => new()
        {
            Id = usuario.Id,
            Nome = usuario.Nome,
            Usuario = usuario.Nome,
            NumeroTelefone = usuario.NumeroTelefone,
            IsAdmin = usuario.IsAdmin,
            FotoPerfil = usuario.FotoPerfil
        };
}
