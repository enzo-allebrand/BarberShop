using System.Reflection;
using App.Api;
using App.Api.Auth;
using App.Api.Controllers;
using App.Api.Erros;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using NSubstitute;
using Xunit;

namespace App.Tests.Security;

public class ControllersSecurityAndRetornoApiTests
{
    private const string CodigoErroTeste = "ABCD2345";

    private readonly ILogErroService _logErroService = Substitute.For<ILogErroService>();
    private readonly JwtIssuerOptions _jwtOptions = MockHelper.CriarJwtOptions();

    public ControllersSecurityAndRetornoApiTests()
    {
        _logErroService.Registrar(Arg.Any<Exception>(), Arg.Any<ContextoErro>()).Returns(CodigoErroTeste);
    }

    private ErroApi CriarErroApi(string ambiente = "Production")
    {
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(ambiente);
        return new ErroApi(_logErroService, Options.Create(_jwtOptions), env);
    }

    private ControllerContext CriarContexto(AuthData? auth = null)
        => MockHelper.CriarControllerContext(auth, _jwtOptions);

    private static Type[] TodosControllers()
        => typeof(BarberShopControllerBase).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .ToArray();

    /* =====================================================================
     * 1. AUDITORIA AUTOMATIZADA DE RBAC E RATE LIMIT EM TODOS OS CONTROLLERS
     * ===================================================================== */

    [Theory]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.Painel))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.DashboardUltimos7Dias))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.IncluirManual))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.AprovarSolicitacao))]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.Cancelar))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.Listar))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.Cadastrar))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.AlterarStatus))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.ConfigurarAgenda))]
    [InlineData(typeof(FuncionariosController), nameof(FuncionariosController.SimularAgenda))]
    [InlineData(typeof(ParametrosController), nameof(ParametrosController.Salvar))]
    [InlineData(typeof(ServicosController), nameof(ServicosController.ListarTodos))]
    [InlineData(typeof(ServicosController), nameof(ServicosController.Incluir))]
    [InlineData(typeof(ServicosController), nameof(ServicosController.AlterarStatus))]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Excluir))]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.FotoPerfil))]
    public void EndpointsAdministrativos_DevemExigirPolicyAdministrador(Type controllerType, string actionName)
    {
        var method = controllerType.GetMethod(actionName);
        Assert.NotNull(method);

        var authorizeAttr = method!.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorizeAttr);
        Assert.Equal(nameof(TipoUsuario.Administrador), authorizeAttr!.Policy);
        Assert.Equal("Administrador", authorizeAttr.Policy);
        Assert.Null(method.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(controllerType.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Fact]
    public void NenhumController_DeveUsarRolesNoAuthorize()
    {
        var authorizes = TodosControllers()
            .SelectMany(t => t.GetCustomAttributes<AuthorizeAttribute>()
                .Concat(t.GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>())))
            .ToList();

        Assert.NotEmpty(authorizes);
        Assert.All(authorizes, a => Assert.Null(a.Roles));
        Assert.All(authorizes.Where(a => a.Policy is not null),
            a => Assert.True(Enum.TryParse<TipoUsuario>(a.Policy, out _), $"Policy desconhecida: {a.Policy}"));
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
    [InlineData(typeof(LoginController), nameof(LoginController.Logar), Startup.PoliticaLogin)]
    [InlineData(typeof(LoginController), nameof(LoginController.LogarAdmin), Startup.PoliticaLogin)]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Cadastrar), Startup.PoliticaLogin)]
    [InlineData(typeof(AgendamentosController), nameof(AgendamentosController.Incluir), Startup.PoliticaAgendamento)]
    public void EndpointsPublicosSensiveis_DevemPossuirRateLimiting(Type controllerType, string actionName, string policyEsperada)
    {
        var method = controllerType.GetMethod(actionName);
        Assert.NotNull(method);

        var rateLimitAttr = method!.GetCustomAttribute<EnableRateLimitingAttribute>()
                            ?? controllerType.GetCustomAttribute<EnableRateLimitingAttribute>();
        Assert.NotNull(rateLimitAttr);
        Assert.Equal(policyEsperada, rateLimitAttr!.PolicyName);
        Assert.Null(method.GetCustomAttribute<DisableRateLimitingAttribute>());
    }

    [Fact]
    public void PoliticasDeRateLimit_DevemTerNomesEsperados()
    {
        Assert.Equal("login", Startup.PoliticaLogin);
        Assert.Equal("agendamento", Startup.PoliticaAgendamento);
    }

    [Fact]
    public void LoginController_DeveSerAnonimo()
    {
        Assert.NotNull(typeof(LoginController).GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(typeof(LoginController).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Theory]
    [InlineData(typeof(AgendamentosController))]
    [InlineData(typeof(FuncionariosController))]
    [InlineData(typeof(HorariosFixosController))]
    [InlineData(typeof(LoginController))]
    [InlineData(typeof(ParametrosController))]
    [InlineData(typeof(ServicosController))]
    [InlineData(typeof(UsuariosController))]
    public void TodosControllers_DevemPossuirApiControllerAttribute(Type controllerType)
    {
        // [ApiController] herdado do BarberShopControllerBase
        Assert.True(typeof(BarberShopControllerBase).IsAssignableFrom(controllerType));
        Assert.NotNull(controllerType.GetCustomAttribute<ApiControllerAttribute>(inherit: true));
    }

    [Fact]
    public void TodosControllersDeNegocio_DevemHerdarDoBarberShopControllerBase()
    {
        var foraDaBase = TodosControllers()
            .Where(t => t != typeof(ErrorController) && !typeof(BarberShopControllerBase).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        Assert.Empty(foraDaBase);
    }

    /* =====================================================================
     * 2. MAPEAMENTO DE ERROS (ErroApi -> RetornoApi + HTTP status)
     * ===================================================================== */

    [Fact]
    public void ErroApi_RegraDeNegocioDeveRetornar400ComStatusAvisoSemLog()
    {
        var resultado = CriarErroApi().Tratar(new RegraNegocioException("O horário selecionado não está mais disponível."), new DefaultHttpContext());

        Assert.Equal(StatusCodes.Status400BadRequest, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusAviso, retorno.Status);
        Assert.Equal("aviso", retorno.Status);
        Assert.Equal("O horário selecionado não está mais disponível.", retorno.Message);
        Assert.Null(retorno.CodigoErro);
        _logErroService.DidNotReceiveWithAnyArgs().Registrar(default!, default!);
    }

    [Fact]
    public void ErroApi_NaoAutenticadoDeveRetornar401ComStatusErroSemLog()
    {
        var resultado = CriarErroApi().Tratar(new NaoAutenticadoException("Usuário ou senha inválidos."), new DefaultHttpContext());

        Assert.Equal(StatusCodes.Status401Unauthorized, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusErro, retorno.Status);
        Assert.Equal("Usuário ou senha inválidos.", retorno.Message);
        Assert.Null(retorno.Data);
        Assert.Null(retorno.Token);
        _logErroService.DidNotReceiveWithAnyArgs().Registrar(default!, default!);
    }

    [Fact]
    public void ErroApi_AcessoNegadoDeveRetornar403ComStatusAcessoNegadoSemLog()
    {
        var resultado = CriarErroApi().Tratar(new AcessoNegadoException("Usuário sem permissão para acessar o painel administrativo."), new DefaultHttpContext());

        Assert.Equal(StatusCodes.Status403Forbidden, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusAcessoNegado, retorno.Status);
        Assert.Equal("acesso_negado", retorno.Status);
        Assert.Null(retorno.Data);
        Assert.Null(retorno.Token);
        _logErroService.DidNotReceiveWithAnyArgs().Registrar(default!, default!);
    }

    [Fact]
    public void ErroApi_ExcecaoInesperadaDeveRetornar500GenericoComCodigoErroSemVazarDetalhes()
    {
        var httpContext = MockHelper.CriarControllerContext(new AuthData(7, TipoUsuario.Cliente), _jwtOptions).HttpContext;
        httpContext.Request.Method = "POST";
        httpContext.Request.Path = "/Agendamentos/Incluir";
        var erro = new Exception("Connection string password leaked here");

        var resultado = CriarErroApi().Tratar(erro, httpContext);

        Assert.Equal(StatusCodes.Status500InternalServerError, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusErro, retorno.Status);
        Assert.Equal(ErroApi.MensagemGenerica, retorno.Message);
        Assert.DoesNotContain("password", retorno.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(CodigoErroTeste, retorno.CodigoErro);

        // O erro real vai para o LogErro com o usuário do token e a rota
        _logErroService.Received(1).Registrar(erro, Arg.Is<ContextoErro>(c =>
            c.UsuarioId == 7 && c.Metodo == "POST" && c.Rota == "/Agendamentos/Incluir" && c.Ip == MockHelper.IpTeste));
    }

    [Fact]
    public void ErroApi_EmDevelopmentDeveMostrarMensagemRealMasAindaRegistrarCodigo()
    {
        var resultado = CriarErroApi("Development").Tratar(new Exception("detalhe técnico"), new DefaultHttpContext());

        Assert.Equal(StatusCodes.Status500InternalServerError, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal("detalhe técnico", retorno.Message);
        Assert.Equal(CodigoErroTeste, retorno.CodigoErro);
    }

    [Fact]
    public void ErroApi_ExcecaoDeDominioEmbrulhadaDeveSerDesembrulhada()
    {
        var resultado = CriarErroApi().Tratar(new AggregateException(new RegraNegocioException("Serviço não encontrado.")), new DefaultHttpContext());

        Assert.Equal(StatusCodes.Status400BadRequest, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusAviso, retorno.Status);
        Assert.Equal("Serviço não encontrado.", retorno.Message);
    }

    [Fact]
    public void ErroApi_TokenInvalidoNoHeaderNaoImpedeRegistroDoErro()
    {
        var httpContext = MockHelper.CriarControllerContext(authorizationHeader: "Bearer token-falso", jwtOptions: _jwtOptions).HttpContext;

        var resultado = CriarErroApi().Tratar(new Exception("falha"), httpContext);

        Assert.Equal(StatusCodes.Status500InternalServerError, resultado.StatusCode);
        _logErroService.Received(1).Registrar(Arg.Any<Exception>(), Arg.Is<ContextoErro>(c => c.UsuarioId == null));
    }

    [Theory]
    [InlineData("Este horário acabou de ser reservado.", "Este horário acabou de ser reservado.")]
    [InlineData(null, ErroApi.MensagemConflitoPadrao)]
    public void ErroApi_IndiceUnicoVioladoDeveRetornar409ComMensagemDaAction(string? mensagemConflito, string mensagemEsperada)
    {
        var resultado = CriarErroApi().Tratar(CriarViolacaoIndiceUnico(), new DefaultHttpContext(), mensagemConflito);

        Assert.Equal(StatusCodes.Status409Conflict, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusAviso, retorno.Status);
        Assert.Equal(mensagemEsperada, retorno.Message);
        _logErroService.DidNotReceiveWithAnyArgs().Registrar(default!, default!);
    }

    [Fact]
    public void RetornoApi_FabricasDevemMontarStatusCorretos()
    {
        var sucesso = RetornoApi.Sucesso(new { Id = 1 }, "ok", "tok");
        Assert.Equal("success", sucesso.Status);
        Assert.Equal("ok", sucesso.Message);
        Assert.Equal("tok", sucesso.Token);
        Assert.NotNull(sucesso.Data);

        Assert.Equal(RetornoApi.StatusAviso, RetornoApi.Erro(new RegraNegocioException("a")).Status);
        Assert.Equal(RetornoApi.StatusAcessoNegado, RetornoApi.Erro(new AcessoNegadoException("b")).Status);
        Assert.Equal(RetornoApi.StatusErro, RetornoApi.Erro(new NaoAutenticadoException("c")).Status);
        Assert.Equal(RetornoApi.StatusErro, RetornoApi.Erro("d").Status);
    }

    [Fact]
    public async Task LogErroActionFilter_DeveTraduzirExcecaoDaActionUsandoMensagemConflito()
    {
        var services = new ServiceCollection();
        services.AddSingleton(CriarErroApi());
        var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };

        var descriptor = new ControllerActionDescriptor
        {
            EndpointMetadata = [new MensagemConflitoAttribute("Este horário acabou de ser reservado. Escolha outro horário disponível.")],
            Parameters = []
        };
        var actionContext = new ActionContext(httpContext, new RouteData(), descriptor);
        var argumentos = new Dictionary<string, object?> { ["id"] = 10 };
        var executando = new ActionExecutingContext(actionContext, [], argumentos, controller: new object());

        ActionExecutedContext? executado = null;
        await new LogErroActionFilter().OnActionExecutionAsync(executando, () =>
        {
            executado = new ActionExecutedContext(actionContext, [], new object()) { Exception = CriarViolacaoIndiceUnico() };
            return Task.FromResult(executado);
        });

        Assert.NotNull(executado);
        Assert.True(executado!.ExceptionHandled);
        var resultado = Assert.IsType<ObjectResult>(executado.Result);
        Assert.Equal(StatusCodes.Status409Conflict, resultado.StatusCode);
        Assert.Equal("Este horário acabou de ser reservado. Escolha outro horário disponível.", Assert.IsType<RetornoApi>(resultado.Value).Message);

        // Parâmetros da action guardados para o log de erros
        var parametros = Assert.IsAssignableFrom<IDictionary<string, object?>>(httpContext.Items[LogErroActionFilter.ChaveParametros]);
        Assert.Equal(10, parametros["id"]);
    }

    private static DbUpdateException CriarViolacaoIndiceUnico()
        => new("Falha ao salvar", new PostgresException("duplicate key value", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation));

    /* =====================================================================
     * 3. CONTROLLERS: RETORNO TIPADO, TOKEN E IDOR
     * ===================================================================== */

    [Fact]
    public void AgendamentosController_Incluir_RegraDeNegocioDeveVirar400ComStatusAviso()
    {
        var service = Substitute.For<IAgendamentosService>();
        service.When(s => s.Incluir(Arg.Any<CriarAgendamentoRequest>(), Arg.Any<AuthData?>(), Arg.Any<string?>()))
            .Do(_ => throw new RegraNegocioException("O horário selecionado não está mais disponível."));

        var controller = new AgendamentosController(service) { ControllerContext = CriarContexto() };

        // Sem try/catch na action: a exceção sobe para o LogErroActionFilter/ErroApi
        var ex = Assert.Throws<RegraNegocioException>(() => controller.Incluir(new CriarAgendamentoRequest()));
        var resultado = CriarErroApi().Tratar(ex, controller.HttpContext);

        Assert.Equal(StatusCodes.Status400BadRequest, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusAviso, retorno.Status);
        Assert.Equal("O horário selecionado não está mais disponível.", retorno.Message);
    }

    [Fact]
    public void AgendamentosController_Incluir_AnonimoDeveRepassarAuthNuloEIp()
    {
        var service = Substitute.For<IAgendamentosService>();
        var controller = new AgendamentosController(service) { ControllerContext = CriarContexto() };
        var request = new CriarAgendamentoRequest();

        var actionResult = controller.Incluir(request);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Equal(RetornoApi.StatusSucesso, Assert.IsType<RetornoApi>(ok.Value).Status);
        service.Received(1).Incluir(request, null, MockHelper.IpTeste);
    }

    [Fact]
    public void AgendamentosController_Incluir_TokenForjadoEmRotaAnonimaDeveSerTratadoComoAnonimo()
    {
        var service = Substitute.For<IAgendamentosService>();
        var tokenForjado = MockHelper.CriarJwtOptions("OutraChaveSecretaComMaisDeTrintaEDoisBytes_Atacante!")
            .Token(new AuthData(1, TipoUsuario.Administrador));
        var controller = new AgendamentosController(service)
        {
            ControllerContext = MockHelper.CriarControllerContext(jwtOptions: _jwtOptions, authorizationHeader: "Bearer " + tokenForjado)
        };
        var request = new CriarAgendamentoRequest();

        controller.Incluir(request);

        service.Received(1).Incluir(request, null, MockHelper.IpTeste);
    }

    [Fact]
    public void AgendamentosController_AprovarSolicitacao_SucessoDeveRetornarDadosTipados()
    {
        var service = Substitute.For<IAgendamentosService>();
        service.AprovarSolicitacao(10, Arg.Any<AuthData>(), Arg.Any<string?>()).Returns("https://wa.me/55999990000?text=ok");

        var controller = new AgendamentosController(service)
        {
            ControllerContext = CriarContexto(new AuthData(1, TipoUsuario.Administrador))
        };

        var actionResult = controller.AprovarSolicitacao(10);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        var retorno = Assert.IsType<RetornoApi>(ok.Value);
        Assert.Equal(RetornoApi.StatusSucesso, retorno.Status);
        var dados = Assert.IsType<AprovarSolicitacaoResponseDTO>(retorno.Data);
        Assert.Equal("https://wa.me/55999990000?text=ok", dados.Url);
        service.Received(1).AprovarSolicitacao(10, Arg.Is<AuthData>(a => a.IdUsuario == 1 && a.EhAdministrador), MockHelper.IpTeste);
    }

    [Fact]
    public void LoginController_Logar_SucessoDeveRetornarUsuarioETokenValido()
    {
        var service = Substitute.For<ILoginService>();
        var usuario = new UsuarioAutenticadoResponseDTO { Id = 10, Nome = "Admin", IsAdmin = true };
        service.Logar(Arg.Any<LoginUsuarioRequestDTO>(), Arg.Any<string?>())
            .Returns(new LoginResultadoDTO { Auth = new AuthData(10, TipoUsuario.Administrador), Usuario = usuario });

        var controller = new LoginController(service) { ControllerContext = CriarContexto() };

        var actionResult = controller.Logar(new LoginUsuarioRequestDTO { Usuario = "admin", Senha = "Admin@123" });

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        var retorno = Assert.IsType<RetornoApi>(ok.Value);
        Assert.Equal(RetornoApi.StatusSucesso, retorno.Status);
        Assert.Same(usuario, retorno.Data);
        Assert.False(string.IsNullOrWhiteSpace(retorno.Token));

        var auth = _jwtOptions.GetAuthData("Bearer " + retorno.Token);
        Assert.Equal(10, auth.IdUsuario);
        Assert.Equal(TipoUsuario.Administrador, auth.Permissao);
        service.Received(1).Logar(Arg.Any<LoginUsuarioRequestDTO>(), MockHelper.IpTeste);
    }

    [Fact]
    public void LoginController_LogarAdmin_UsuarioComumDeveReceber403ComStatusAcessoNegadoSemToken()
    {
        var service = Substitute.For<ILoginService>();
        service.LogarAdmin(Arg.Any<LoginUsuarioRequestDTO>(), Arg.Any<string?>())
            .Returns(_ => throw new AcessoNegadoException("Usuário sem permissão para acessar o painel administrativo."));

        var controller = new LoginController(service) { ControllerContext = CriarContexto() };

        var ex = Assert.Throws<AcessoNegadoException>(() =>
            controller.LogarAdmin(new LoginUsuarioRequestDTO { Usuario = "Cliente", Senha = "123" }));
        var resultado = CriarErroApi().Tratar(ex, controller.HttpContext);

        Assert.Equal(StatusCodes.Status403Forbidden, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusAcessoNegado, retorno.Status);
        Assert.Null(retorno.Data);
        Assert.Null(retorno.Token);
    }

    [Fact]
    public void LoginController_Logar_CredenciaisInvalidasDevemRetornar401ComStatusErro()
    {
        var service = Substitute.For<ILoginService>();
        service.Logar(Arg.Any<LoginUsuarioRequestDTO>(), Arg.Any<string?>())
            .Returns(_ => throw new NaoAutenticadoException("Usuário ou senha inválidos."));

        var controller = new LoginController(service) { ControllerContext = CriarContexto() };

        var ex = Assert.Throws<NaoAutenticadoException>(() =>
            controller.Logar(new LoginUsuarioRequestDTO { Usuario = "x", Senha = "y" }));
        var resultado = CriarErroApi().Tratar(ex, controller.HttpContext);

        Assert.Equal(StatusCodes.Status401Unauthorized, resultado.StatusCode);
        var retorno = Assert.IsType<RetornoApi>(resultado.Value);
        Assert.Equal(RetornoApi.StatusErro, retorno.Status);
        Assert.Equal("Usuário ou senha inválidos.", retorno.Message);
        Assert.Null(retorno.Token);
    }

    [Fact]
    public void UsuariosController_Editar_DeveRepassarApenasAuthDoJwtIgnorandoBodyId_PrevencaoIDOR()
    {
        var service = Substitute.For<IUsuariosService>();
        var controller = new UsuariosController(service)
        {
            ControllerContext = CriarContexto(new AuthData(7, TipoUsuario.Cliente))
        };

        var requestAdulterado = new EditarUsuarioRequestDTO { Id = 999, Nome = "Alice", NumeroTelefone = "55999990000" };
        var actionResult = controller.Editar(requestAdulterado);

        var ok = Assert.IsType<OkObjectResult>(actionResult.Result);
        var retorno = Assert.IsType<RetornoApi>(ok.Value);
        Assert.Equal(RetornoApi.StatusSucesso, retorno.Status);

        // Confirma que o controller passou 7 (do JWT), jamais 999 (do payload)!
        service.Received(1).Editar(requestAdulterado, Arg.Is<AuthData>(a => a.IdUsuario == 7 && a.Permissao == TipoUsuario.Cliente), MockHelper.IpTeste);
        service.DidNotReceive().Editar(Arg.Any<EditarUsuarioRequestDTO>(), Arg.Is<AuthData>(a => a.IdUsuario == 999), Arg.Any<string?>());
    }

    [Fact]
    public void UsuariosController_SemTokenOuComTokenForjadoNaoDeveChamarService()
    {
        var service = Substitute.For<IUsuariosService>();
        var semToken = new UsuariosController(service) { ControllerContext = CriarContexto() };

        var tokenForjado = MockHelper.CriarJwtOptions("OutraChaveSecretaComMaisDeTrintaEDoisBytes_Atacante!")
            .Token(new AuthData(1, TipoUsuario.Administrador));
        var comTokenForjado = new UsuariosController(service)
        {
            ControllerContext = MockHelper.CriarControllerContext(jwtOptions: _jwtOptions, authorizationHeader: "Bearer " + tokenForjado)
        };

        Assert.Throws<NaoAutenticadoException>(() => semToken.Excluir(5));
        Assert.Throws<NaoAutenticadoException>(() => comTokenForjado.Excluir(5));
        service.DidNotReceiveWithAnyArgs().Excluir(default, default!, default);
    }

    [Fact]
    public void HorariosFixosController_ListarEExcluir_DeveSempreUsarAuthDoJwt_PrevencaoIDOR()
    {
        var service = Substitute.For<IHorariosFixosService>();
        service.ListarPorUsuario(Arg.Any<AuthData>()).Returns([]);

        var controller = new HorariosFixosController(service)
        {
            ControllerContext = CriarContexto(new AuthData(12, TipoUsuario.Cliente))
        };

        controller.ListarPorUsuario();
        controller.Excluir(55);

        service.Received(1).ListarPorUsuario(Arg.Is<AuthData>(a => a.IdUsuario == 12));
        service.Received(1).Excluir(55, Arg.Is<AuthData>(a => a.IdUsuario == 12 && !a.EhAdministrador), MockHelper.IpTeste);
    }

    [Fact]
    public async Task UsuariosController_UploadFotoPerfil_DeveRetornarAvisoQuandoArquivoVazioOuAcimaDoLimite()
    {
        var service = Substitute.For<IUsuariosService>();
        var controller = new UsuariosController(service)
        {
            ControllerContext = CriarContexto(new AuthData(7, TipoUsuario.Cliente))
        };
        var erroApi = CriarErroApi();

        var exNulo = await Assert.ThrowsAsync<RegraNegocioException>(() => controller.UploadFotoPerfil(null));
        var resultadoNulo = erroApi.Tratar(exNulo, controller.HttpContext);
        Assert.Equal(StatusCodes.Status400BadRequest, resultadoNulo.StatusCode);
        Assert.Equal(RetornoApi.StatusAviso, Assert.IsType<RetornoApi>(resultadoNulo.Value).Status);

        var fileGrande = Substitute.For<IFormFile>();
        fileGrande.Length.Returns(3 * 1024 * 1024);
        var exGrande = await Assert.ThrowsAsync<RegraNegocioException>(() => controller.UploadFotoPerfil(fileGrande));
        var resultadoGrande = erroApi.Tratar(exGrande, controller.HttpContext);
        Assert.Equal(StatusCodes.Status400BadRequest, resultadoGrande.StatusCode);
        Assert.Equal(RetornoApi.StatusAviso, Assert.IsType<RetornoApi>(resultadoGrande.Value).Status);

        service.DidNotReceiveWithAnyArgs().AtualizarFotoPerfil(default!, default!, default!, default);
    }
}
