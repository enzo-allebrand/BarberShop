using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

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
    {
        var agora = DateTime.Now;

        return _funcionarioRepository
            .Query(x => true)
            .OrderBy(f => f.Usuario.Nome)
            .Select(f => new
            {
                f.Id,
                f.UsuarioId,
                f.Usuario.Nome,
                f.Usuario.NumeroTelefone,
                f.Usuario.FotoPerfil,
                f.Ativo,
                Agenda = new AberturaAgenda.Configuracao(f.AgendaModo, f.AgendaDiaAbertura, f.AgendaHoraAbertura, f.AgendaUltimoDia, f.AgendaDiasJanela)
            })
            .AsEnumerable()
            .Select(f => new FuncionarioResponseDTO
            {
                Id = f.Id,
                UsuarioId = f.UsuarioId,
                Nome = f.Nome,
                NumeroTelefone = f.NumeroTelefone,
                FotoPerfil = f.FotoPerfil,
                Ativo = f.Ativo,
                AgendaModo = (int)f.Agenda.Modo,
                AgendaDiaAbertura = (int?)f.Agenda.DiaAbertura,
                AgendaHoraAbertura = f.Agenda.HoraAbertura,
                AgendaUltimoDia = (int?)f.Agenda.UltimoDia,
                AgendaDiasJanela = f.Agenda.DiasJanela,
                Agenda = AberturaAgenda.Situacao(f.Agenda, agora)
            })
            .ToList();
    }

    public IEnumerable<FuncionarioPublicoResponseDTO> ListarAtivos()
    {
        var agora = DateTime.Now;

        return _funcionarioRepository
            .Query(x => x.Ativo)
            .OrderBy(f => f.Usuario.Nome)
            .Select(f => new
            {
                f.Id,
                f.Usuario.Nome,
                f.Usuario.FotoPerfil,
                Agenda = new AberturaAgenda.Configuracao(f.AgendaModo, f.AgendaDiaAbertura, f.AgendaHoraAbertura, f.AgendaUltimoDia, f.AgendaDiasJanela)
            })
            .AsEnumerable()
            .Select(f => new FuncionarioPublicoResponseDTO
            {
                Id = f.Id,
                Nome = f.Nome,
                FotoPerfil = f.FotoPerfil,
                Agenda = AberturaAgenda.Situacao(f.Agenda, agora)
            })
            .ToList();
    }

    public void ConfigurarAgenda(ConfigurarAgendaRequestDTO request, AuthData auth, string? ip)
    {
        var configuracao = AberturaAgenda.Validar(request);
        var funcionario = _funcionarioRepository.FindById(request.FuncionarioId)
                          ?? throw new RegraNegocioException("Funcionário não encontrado.");

        var antes = AberturaAgenda.Descrever(AberturaAgenda.De(funcionario));

        funcionario.AgendaModo = configuracao.Modo;
        funcionario.AgendaDiaAbertura = configuracao.DiaAbertura;
        funcionario.AgendaHoraAbertura = configuracao.HoraAbertura;
        funcionario.AgendaUltimoDia = configuracao.UltimoDia;
        funcionario.AgendaDiasJanela = configuracao.DiasJanela;
        _funcionarioRepository.Update(funcionario);

        _logService.InsereLog(auth, $"Configurou a abertura da agenda do funcionário {funcionario.Id}.", ip,
            usuarioAlvoId: funcionario.UsuarioId,
            antes: JsonLog.Serializar(new { Agenda = antes }),
            depois: JsonLog.Serializar(new { Agenda = AberturaAgenda.Descrever(configuracao) }));
    }

    // Prévia no formulário do painel: o que a regra libera agora, sem gravar.
    public SituacaoAgendaDTO SimularAgenda(ConfigurarAgendaRequestDTO request)
        => AberturaAgenda.Situacao(AberturaAgenda.Validar(request), DateTime.Now);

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
