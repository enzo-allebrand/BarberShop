using App.Common;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repository;

namespace App.Application.Services;

public class UsuariosService : IUsuariosService
{
    private const int TamanhoMinimoSenha = 6;
    private const int TamanhoMaximoTexto = 100;

    private readonly IRepositoryBase<Usuarios> _usuarioRepository;
    private readonly IRepositoryBase<Funcionarios> _funcionarioRepository;
    private readonly ITokenService _tokenService;

    public UsuariosService(
        IRepositoryBase<Usuarios> usuarioRepository,
        IRepositoryBase<Funcionarios> funcionarioRepository,
        ITokenService tokenService)
    {
        _usuarioRepository = usuarioRepository;
        _funcionarioRepository = funcionarioRepository;
        _tokenService = tokenService;
    }

    public IEnumerable<Usuarios> Listar()
        => _usuarioRepository.Query(x => true).ToList();

    public void Cadastrar(CadastrarUsuarioRequestDTO requestDto)
        => CriarUsuario(requestDto.Nome, requestDto.NumeroTelefone, requestDto.Senha, isAdmin: false);

    public int CadastrarComoAdmin(string nome, string telefone, string senha)
        => CriarUsuario(nome, telefone, senha, isAdmin: true).Id;

    private Usuarios CriarUsuario(string nome, string telefone, string senha, bool isAdmin)
    {
        if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(senha) || string.IsNullOrWhiteSpace(telefone))
        {
            throw new InvalidOperationException("Usuário, telefone e senha são obrigatórios.");
        }

        var nomeNormalizado = nome.Trim();
        var senhaNormalizada = senha.Trim();
        var telefoneNormalizado = TextoHelper.NormalizarTelefone(telefone);

        if (nomeNormalizado.Length > TamanhoMaximoTexto)
        {
            throw new InvalidOperationException($"O nome deve ter no máximo {TamanhoMaximoTexto} caracteres.");
        }

        if (senhaNormalizada.Length < TamanhoMinimoSenha || senhaNormalizada.Length > TamanhoMaximoTexto)
        {
            throw new InvalidOperationException($"A senha deve ter entre {TamanhoMinimoSenha} e {TamanhoMaximoTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(telefoneNormalizado) || telefoneNormalizado.Length < 10 || telefoneNormalizado.Length > 15)
        {
            throw new InvalidOperationException("Informe um telefone válido com DDD.");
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

    public UsuarioAutenticadoResponseDTO Logar(LoginUsuarioRequestDTO requestDto)
    {
        if (string.IsNullOrWhiteSpace(requestDto.Usuario) || string.IsNullOrWhiteSpace(requestDto.Senha))
        {
            throw new UnauthorizedAccessException("Usuário ou senha inválidos.");
        }

        var nomeNormalizado = requestDto.Usuario.Trim().ToLowerInvariant();
        var senhaPlana = requestDto.Senha.Trim();

        var usuario = _usuarioRepository
            .Query(x => x.Nome.ToLower() == nomeNormalizado)
            .FirstOrDefault();

        if (usuario is null || !Criptografia.VerificarHash(senhaPlana, usuario.Senha, out var precisaAtualizarHash))
        {
            throw new UnauthorizedAccessException("Usuário ou senha inválidos.");
        }

        var funcionario = _funcionarioRepository.Query(x => x.UsuarioId == usuario.Id).FirstOrDefault();
        if (funcionario is { Ativo: false })
        {
            throw new UnauthorizedAccessException("Usuário inativo.");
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

        var token = _tokenService.GerarToken(usuario);

        return MapearUsuarioAutenticado(usuario, token);
    }

    public UsuarioAutenticadoResponseDTO ObterPerfil(int usuarioId)
    {
        var usuario = _usuarioRepository.Query(x => x.Id == usuarioId).FirstOrDefault()
                      ?? throw new UnauthorizedAccessException("Sessão inválida.");

        var funcionario = _funcionarioRepository.Query(x => x.UsuarioId == usuario.Id).FirstOrDefault();
        if (funcionario is { Ativo: false })
        {
            throw new UnauthorizedAccessException("Usuário inativo.");
        }

        return MapearUsuarioAutenticado(usuario, token: null);
    }

    public void Excluir(int id, int usuarioSolicitanteId)
    {
        if (id == usuarioSolicitanteId)
        {
            throw new InvalidOperationException("Você não pode excluir a própria conta.");
        }

        var usuario = _usuarioRepository.FindById(id)
                      ?? throw new InvalidOperationException("Usuário não encontrado.");

        if (usuario.IsAdmin && !_usuarioRepository.Query(x => x.IsAdmin && x.Id != id).Any())
        {
            throw new InvalidOperationException("Não é possível excluir o último administrador do sistema.");
        }

        _usuarioRepository.Remove(usuario);
    }

    public void Editar(int usuarioAutenticadoId, EditarUsuarioRequestDTO request)
    {
        if (string.IsNullOrWhiteSpace(request.Nome) || string.IsNullOrWhiteSpace(request.NumeroTelefone))
        {
            throw new InvalidOperationException("Nome e telefone são obrigatórios.");
        }

        var usuario = _usuarioRepository.FindById(usuarioAutenticadoId)
                      ?? throw new InvalidOperationException("Usuário não encontrado.");

        var nomeNormalizado = request.Nome.Trim();
        var telefoneNormalizado = TextoHelper.NormalizarTelefone(request.NumeroTelefone);

        if (nomeNormalizado.Length > TamanhoMaximoTexto)
        {
            throw new InvalidOperationException($"O nome deve ter no máximo {TamanhoMaximoTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(telefoneNormalizado) || telefoneNormalizado.Length < 10 || telefoneNormalizado.Length > 15)
        {
            throw new InvalidOperationException("Informe um telefone válido com DDD.");
        }

        ValidarDadosUnicos(nomeNormalizado, telefoneNormalizado, idParaIgnorar: usuario.Id);

        usuario.Nome = nomeNormalizado;
        usuario.NumeroTelefone = telefoneNormalizado;

        _usuarioRepository.Update(usuario);
    }

    public string AtualizarFotoPerfil(int usuarioAutenticadoId, string nomeArquivo, byte[] conteudo)
    {
        var extensoesPermitidas = new[] { ".png", ".jpg", ".jpeg", ".webp" };
        var extensao = Path.GetExtension(nomeArquivo).ToLowerInvariant();

        if (!extensoesPermitidas.Contains(extensao))
        {
            throw new InvalidOperationException("Formato de imagem inválido. Envie PNG, JPG ou WebP.");
        }

        if (conteudo is null || conteudo.Length == 0)
        {
            throw new InvalidOperationException("Nenhuma imagem foi enviada.");
        }

        if (conteudo.Length > ImagemHelper.TamanhoMaximoBytes)
        {
            throw new InvalidOperationException("A imagem deve ter no máximo 2 MB.");
        }

        if (!ImagemHelper.ValidarAssinaturaImagem(conteudo))
        {
            throw new InvalidOperationException("O arquivo enviado não é uma imagem válida.");
        }

        var usuario = _usuarioRepository.FindById(usuarioAutenticadoId)
                      ?? throw new InvalidOperationException("Usuário não encontrado.");

        var fotoPerfil = Convert.ToBase64String(conteudo);
        usuario.FotoPerfil = fotoPerfil;
        _usuarioRepository.Update(usuario);

        return fotoPerfil;
    }

    private void ValidarDadosUnicos(string nome, string telefone, int? idParaIgnorar)
    {
        var idIgnorar = idParaIgnorar ?? 0;

        if (_usuarioRepository.Query(x => x.NumeroTelefone == telefone && x.Id != idIgnorar).Any())
        {
            throw new InvalidOperationException("Já existe um cadastro para esse telefone.");
        }

        var nomeLower = nome.ToLowerInvariant();
        if (_usuarioRepository.Query(x => x.Nome.ToLower() == nomeLower && x.Id != idIgnorar).Any())
        {
            throw new InvalidOperationException("Já existe um cadastro para esse usuário.");
        }
    }

    private static UsuarioAutenticadoResponseDTO MapearUsuarioAutenticado(Usuarios usuario, string? token)
        => new()
        {
            Id = usuario.Id,
            Nome = usuario.Nome,
            Usuario = usuario.Nome,
            NumeroTelefone = usuario.NumeroTelefone,
            IsAdmin = usuario.IsAdmin,
            FotoPerfil = usuario.FotoPerfil,
            Token = token
        };
}
