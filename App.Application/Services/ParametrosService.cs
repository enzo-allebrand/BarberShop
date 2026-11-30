using App.Common;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;

namespace App.Application.Services;

public class ParametrosService : IParametrosService
{
    private static readonly TimeSpan HorarioAberturaPadrao = TimeSpan.FromHours(9);
    private static readonly TimeSpan HorarioFechamentoPadrao = TimeSpan.FromHours(18);

    private readonly IRepositoryBase<Parametros> _parametrosRepository;
    private readonly IRepositoryBase<FolgasFeriados> _folgaFeriadoRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ILogService _logService;

    public ParametrosService(
        IRepositoryBase<Parametros> parametrosRepository,
        IRepositoryBase<FolgasFeriados> folgaFeriadoRepository,
        IUnitOfWork unitOfWork,
        ILogService logService)
    {
        _parametrosRepository = parametrosRepository;
        _folgaFeriadoRepository = folgaFeriadoRepository;
        _unitOfWork = unitOfWork;
        _logService = logService;
    }

    public ParametrosResponseDTO Obter()
    {
        var parametros = _parametrosRepository
            .Query(x => true)
            .Select(x => new
            {
                x.Id,
                x.HorarioAbertura,
                x.HorarioFechamento,
                x.DiasFuncionamento,
                x.TelefonePrincipal,
                x.TelefoneSecundario,
                x.Localizacao
            })
            .FirstOrDefault();

        if (parametros is null)
        {
            return new ParametrosResponseDTO
            {
                HorarioAbertura = HorarioAberturaPadrao,
                HorarioFechamento = HorarioFechamentoPadrao,
                DiasFuncionamento = DiasFuncionamentoEnum.AteSabado,
                DatasFolgaFeriado = new List<string>(),
                TelefonePrincipal = null,
                TelefoneSecundario = null,
                Localizacao = null
            };
        }

        var folgas = _folgaFeriadoRepository
            .Query(x => x.ParametrosId == parametros.Id)
            .OrderBy(x => x.Data)
            .Select(x => x.Data)
            .ToList()
            .Select(data => data.ToString("yyyy-MM-dd"))
            .ToList();

        return new ParametrosResponseDTO
        {
            HorarioAbertura = parametros.HorarioAbertura,
            HorarioFechamento = parametros.HorarioFechamento ?? HorarioFechamentoPadrao,
            DiasFuncionamento = parametros.DiasFuncionamento,
            DatasFolgaFeriado = folgas,
            TelefonePrincipal = parametros.TelefonePrincipal,
            TelefoneSecundario = parametros.TelefoneSecundario,
            Localizacao = parametros.Localizacao
        };
    }

    public void Salvar(SalvarParametrosRequestDTO requestDto, AuthData auth, string? ip)
    {
        if (requestDto.HorarioAbertura <= TimeSpan.Zero || requestDto.HorarioAbertura >= TimeSpan.FromDays(1))
        {
            throw new RegraNegocioException("Informe um horário de abertura válido.");
        }

        if (requestDto.HorarioFechamento is not null
            && (requestDto.HorarioFechamento <= requestDto.HorarioAbertura || requestDto.HorarioFechamento >= TimeSpan.FromDays(1)))
        {
            throw new RegraNegocioException("O horário de fechamento deve ser maior que o horário de abertura.");
        }

        if (!Enum.IsDefined(typeof(DiasFuncionamentoEnum), requestDto.DiasFuncionamento))
        {
            throw new RegraNegocioException("Dias de funcionamento inválidos.");
        }

        if (string.IsNullOrWhiteSpace(requestDto.TelefonePrincipal))
        {
            throw new RegraNegocioException("Informe o telefone principal.");
        }

        var telefonePrincipalDigits = TextoHelper.NormalizarTelefone(requestDto.TelefonePrincipal);
        if (string.IsNullOrWhiteSpace(telefonePrincipalDigits) || telefonePrincipalDigits.Length < 10 || telefonePrincipalDigits.Length > 15)
        {
            throw new RegraNegocioException("Informe um telefone principal válido.");
        }

        if (!string.IsNullOrWhiteSpace(requestDto.Localizacao) && requestDto.Localizacao.Trim().Length > 300)
        {
            throw new RegraNegocioException("A localização deve ter no máximo 300 caracteres.");
        }

        var antes = JsonLog.Serializar(Obter());

        _unitOfWork.ExecuteInTransaction(() =>
        {
            var parametrosIdExistente = _parametrosRepository
                .Query(x => true)
                .Select(x => (int?)x.Id)
                .FirstOrDefault();

            Parametros parametros;
            if (parametrosIdExistente is null)
            {
                parametros = new Parametros
                {
                    HorarioAbertura = requestDto.HorarioAbertura,
                    HorarioFechamento = requestDto.HorarioFechamento,
                    DiasFuncionamento = requestDto.DiasFuncionamento,
                    TelefonePrincipal = requestDto.TelefonePrincipal.Trim(),
                    TelefoneSecundario = string.IsNullOrWhiteSpace(requestDto.TelefoneSecundario) ? null : requestDto.TelefoneSecundario.Trim(),
                    Localizacao = string.IsNullOrWhiteSpace(requestDto.Localizacao) ? null : requestDto.Localizacao.Trim()
                };
                _parametrosRepository.Insert(parametros);
            }
            else
            {
                parametros = _parametrosRepository.FindById(parametrosIdExistente.Value)
                             ?? throw new RegraNegocioException("Parâmetros não encontrados.");

                parametros.HorarioAbertura = requestDto.HorarioAbertura;
                parametros.HorarioFechamento = requestDto.HorarioFechamento;
                parametros.DiasFuncionamento = requestDto.DiasFuncionamento;
                parametros.TelefonePrincipal = requestDto.TelefonePrincipal.Trim();
                parametros.TelefoneSecundario = string.IsNullOrWhiteSpace(requestDto.TelefoneSecundario) ? null : requestDto.TelefoneSecundario.Trim();
                parametros.Localizacao = string.IsNullOrWhiteSpace(requestDto.Localizacao) ? null : requestDto.Localizacao.Trim();
                _parametrosRepository.Update(parametros);
            }

            SincronizarFolgas(parametros.Id, requestDto.DatasFolgaFeriado);
        });

        _logService.InsereLog(auth, "Alterou os parâmetros da barbearia.", ip, antes: antes, depois: JsonLog.Serializar(requestDto));
    }

    private void SincronizarFolgas(int parametrosId, IEnumerable<DateTime>? datasRequest)
    {
        var datasDesejadas = (datasRequest ?? [])
            .Select(x => x.Date)
            .Distinct()
            .ToHashSet();

        var folgasAtuais = _folgaFeriadoRepository
            .Query(x => x.ParametrosId == parametrosId)
            .ToList();

        var paraRemover = folgasAtuais
            .Where(x => !datasDesejadas.Contains(x.Data.Date))
            .Select(x => _folgaFeriadoRepository.FindById(x.Id))
            .Where(x => x is not null)
            .Cast<FolgasFeriados>()
            .ToList();

        if (paraRemover.Count > 0)
        {
            _folgaFeriadoRepository.RemoveRange(paraRemover);
        }

        var datasExistentes = folgasAtuais.Select(x => x.Data.Date).ToHashSet();
        var paraInserir = datasDesejadas
            .Where(x => !datasExistentes.Contains(x))
            .Select(data => new FolgasFeriados
            {
                ParametrosId = parametrosId,
                Data = data
            })
            .ToList();

        if (paraInserir.Count > 0)
        {
            _folgaFeriadoRepository.InsertRange(paraInserir);
        }
    }
}
