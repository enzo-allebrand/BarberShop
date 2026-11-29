using System.Reflection;
using App.Api.Controllers;
using App.Domain.DTO;
using App.Domain.Enums;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace App.Tests.Security;

public class ControllersSecurityAndRetornoApiTests
{
    /* =====================================================================
     * 1. AUDITORIA AUTOMATIZADA DE RBAC E RATE LIMIT EM TODOS OS CONTROLLERS
     * ===================================================================== */

    [Theory]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.Listar))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.DashboardUltimos7Dias))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.IncluirManual))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.AprovarSolicitacao))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.Cancelar))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.Listar))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.Cadastrar))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.AlterarStatus))]
    [InlineData(typeof(ParametrosController), nameof(ParametrosController.Salvar))]
    [InlineData(typeof(ServicosController), nameof(ServicosController.ListarTodos))]
    [InlineData(typeof(ServicosController), nameof(ServicosController.Incluir))]
    [InlineData(typeof(ServicosController), nameof(ServicosController.AlterarStatus))]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Excluir))]
    public void EndpointsAdministrativos_DevemExigirRoleAdmin(Type controllerType, string actionName)
    {
        var method = controllerType.GetMethod(actionName);
        Assert.NotNull(method);

        var authorizeAttr = method!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorizeAttr);
        Assert.Equal("Admin", authorizeAttr!.Roles);
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Theory]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Me))]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Editar))]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.UploadFotoPerfil))]
    [InlineData(typeof(HorariosFixosController), nameof(HorariosFixosController.ListarPorUsuario))]
    [InlineData(typeof(HorariosFixosController), nameof(HorariosFixosController.Incluir))]
    [InlineData(typeof(HorariosFixosController), nameof(HorariosFixosController.Excluir))]
    public void EndpointsDeUsuarioAutenticado_DevemExigirAuthorize(Type controllerType, string actionName)
    {
        var method = controllerType.GetMethod(actionName);
        Assert.NotNull(method);

        var authorizeNaAcaoOuClasse = method!.GetCustomAttribute<AuthorizeAttribute>()
                                      ?? controllerType.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorizeNaAcaoOuClasse);
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Theory]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Logar), "auth")]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.LogarAdmin), "auth")]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Cadastrar), "auth")]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.Incluir), "agendamento")]
    public void EndpointsPublicosSensiveis_DevemPossuirRateLimiting(Type controllerType, string actionName, string policyEsperada)
    {
        var method = controllerType.GetMethod(actionName);
        Assert.NotNull(method);

        var rateLimitAttr = method!.GetCustomAttribute<EnableRateLimitingAttribute>();
        Assert.NotNull(rateLimitAttr);
        Assert.Equal(policyEsperada, rateLimitAttr!.PolicyName);
    }

    [Theory]
    [InlineData(typeof(AgendamentosController))]
    [InlineData(typeof(FuncionariosController))]
    [InlineData(typeof(HorariosFixosController))]
    [InlineData(typeof(ParametrosController))]
    [InlineData(typeof(ServicosController))]
    [InlineData(typeof(UsuariosController))]
    public void TodosControllers_DevemPossuirApiControllerAttribute(Type controllerType)
    {
        Assert.NotNull(controllerType.GetCustomAttribute<ApiControllerAttribute>());
    }

    /* =====================================================================
     * 2. TESTES DE RETORNO TIPADO (RetornoApi: Sucesso / Aviso / Erro) E IDOR
     * ===================================================================== */

    [Fact]
    public void AgendamentosController_Incluir_RegraDeNegocioDeveRetornar400ComTipoAviso()
    {
        var service = new Mock<IAgendamentosService>();
        service.Setup(s => s.Incluir(It.IsAny<CriarAgendamentoRequest>()))
            .Throws(new InvalidOperationException("O horário selecionado não está mais disponível."));

        var controller = new AgendamentosController(service.Object, NullLogger<AgendamentosController>.Instance);

        var actionResult = controller.Incluir(new CriarAgendamentoRequest());

        var badRequest = Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        var retorno = Assert.IsType<RetornoApi>(badRequest.Value);
        Assert.Equal(TipoRetornoApi.Aviso, retorno.Tipo);
        Assert.Equal("O horário selecionado não está mais disponível.", retorno.Mensagem);
    }

    [Fact]
    public void AgendamentosController_Incluir_ExcecaoInesperadaDeveRetornar500ComTipoErroSemVazarDetalhes()
    {
        var service = new Mock<IAgendamentosService>();
        service.Setup(s => s.Incluir(It.IsAny<CriarAgendamentoRequest>()))
            .Throws(new Exception("Connection string password leaked here"));

        var controller = new AgendamentosController(service.Object, NullLogger<AgendamentosController>.Instance);

        var actionResult = controller.Incluir(new CriarAgendamentoRequest());

        var serverError = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, serverError.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(serverError.Value);
        Assert.Equal(TipoRetornoApi.Erro, retorno.Tipo);
        Assert.DoesNotContain("password", retorno.Mensagem, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AgendamentosController_AprovarSolicitacao_SucessoDeveRetornarDadosTipados()
    {
        var service = new Mock<IAgendamentosService>();
        service.Setup(s => s.AprovarSolicitacao(10)).Returns("https://wa.me/55999990000?text=ok");

        var controller = new AgendamentosController(service.Object, NullLogger<AgendamentosController>.Instance);

        var actionResult = controller.AprovarSolicitacao(10);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        var retorno = Assert.IsType<RetornoApi<AprovarSolicitacaoResponseDTO>>(ok.Value);
        Assert.Equal(TipoRetornoApi.Sucesso, retorno.Tipo);
        Assert.Equal("https://wa.me/55999990000?text=ok", retorno.Dados?.Url);
    }

    [Fact]
    public void UsuariosController_LogarAdmin_UsuarioComumDeveReceber403ComTipoErro()
    {
        var service = new Mock<IUsuariosService>();
        service.Setup(s => s.Logar(It.IsAny<LoginUsuarioRequestDTO>()))
            .Returns(new UsuarioAutenticadoResponseDTO { Id = 2, Nome = "Cliente", IsAdmin = false, Token = "tok" });

        var controller = new UsuariosController(service.Object, NullLogger<UsuariosController>.Instance);

        var actionResult = controller.LogarAdmin(new LoginUsuarioRequestDTO { Usuario = "Cliente", Senha = "123" });

        var forbidden = Assert.IsType<ObjectResult>(actionResult.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        var retorno = Assert.IsType<RetornoApi<UsuarioAutenticadoResponseDTO>>(forbidden.Value);
        Assert.Equal(TipoRetornoApi.Erro, retorno.Tipo);
        Assert.Null(retorno.Dados);
    }

    [Fact]
    public void UsuariosController_Logar_CredenciaisInvalidasDevemRetornar401ComTipoErro()
    {
        var service = new Mock<IUsuariosService>();
        service.Setup(s => s.Logar(It.IsAny<LoginUsuarioRequestDTO>()))
            .Throws(new UnauthorizedAccessException("Usuário ou senha inválidos."));

        var controller = new UsuariosController(service.Object, NullLogger<UsuariosController>.Instance);

        var actionResult = controller.Logar(new LoginUsuarioRequestDTO { Usuario = "x", Senha = "y" });

        var unauth = Assert.IsType<UnauthorizedObjectResult>(actionResult.Result);
        var retorno = Assert.IsType<RetornoApi<UsuarioAutenticadoResponseDTO>>(unauth.Value);
        Assert.Equal(TipoRetornoApi.Erro, retorno.Tipo);
        Assert.Equal("Usuário ou senha inválidos.", retorno.Mensagem);
    }

    [Fact]
    public void UsuariosController_Editar_DeveRepassarApenasIdDasClaimsJwtIgnorandoBodyId_PrevencaoIDOR()
    {
        var service = new Mock<IUsuariosService>();
        var controller = new UsuariosController(service.Object, NullLogger<UsuariosController>.Instance)
        {
            ControllerContext = MockHelper.CriarControllerContextAutenticado(usuarioId: 7, nome: "Alice", isAdmin: false)
        };

        var requestAdulterado = new EditarUsuarioRequestDTO { Id = 999, Nome = "Alice", NumeroTelefone = "55999990000" };
        var actionResult = controller.Editar(requestAdulterado);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        var retorno = Assert.IsType<RetornoApi>(ok.Value);
        Assert.Equal(TipoRetornoApi.Sucesso, retorno.Tipo);

        // Confirma que o controller passou 7 (do JWT), jamais 999 (do payload)!
        service.Verify(s => s.Editar(7, requestAdulterado), Times.Once);
        service.Verify(s => s.Editar(999, It.IsAny<EditarUsuarioRequestDTO>()), Times.Never);
    }

    [Fact]
    public void HorariosFixosController_ListarEExcluir_DeveSempreUsarClaimsDoJwt_PrevencaoIDOR()
    {
        var service = new Mock<IHorariosFixosService>();
        service.Setup(s => s.ListarPorUsuario(12)).Returns([]);

        var controller = new HorariosFixosController(service.Object, NullLogger<HorariosFixosController>.Instance)
        {
            ControllerContext = MockHelper.CriarControllerContextAutenticado(usuarioId: 12, isAdmin: false)
        };

        controller.ListarPorUsuario();
        controller.Excluir(55);

        service.Verify(s => s.ListarPorUsuario(12), Times.Once);
        service.Verify(s => s.Excluir(55, 12, false), Times.Once);
    }

    [Fact]
    public async Task UsuariosController_UploadFotoPerfil_DeveRetornarAvisoQuandoArquivoVazioOuAcimaDoLimite()
    {
        var service = new Mock<IUsuariosService>();
        var controller = new UsuariosController(service.Object, NullLogger<UsuariosController>.Instance)
        {
            ControllerContext = MockHelper.CriarControllerContextAutenticado(usuarioId: 7)
        };

        var resultNulo = await controller.UploadFotoPerfil(null);
        var badReqNulo = Assert.IsType<BadRequestObjectResult>(resultNulo.Result);
        var retornoNulo = Assert.IsType<RetornoApi<FotoPerfilResponseDTO>>(badReqNulo.Value);
        Assert.Equal(TipoRetornoApi.Aviso, retornoNulo.Tipo);

        var fileGrande = new Mock<IFormFile>();
        fileGrande.Setup(f => f.Length).Returns(3 * 1024 * 1024);
        var resultGrande = await controller.UploadFotoPerfil(fileGrande.Object);
        var badReqGrande = Assert.IsType<BadRequestObjectResult>(resultGrande.Result);
        var retornoGrande = Assert.IsType<RetornoApi<FotoPerfilResponseDTO>>(badReqGrande.Value);
        Assert.Equal(TipoRetornoApi.Aviso, retornoGrande.Tipo);
    }
}
