using System.Reflection;
using App.Application.Services;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Domain.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class LogErroServiceTests
{
    public static TheoryData<Exception> ExcecoesDeDominio => new()
    {
        new RegraNegocioException("aviso"),
        new AcessoNegadoException("sem permissão"),
        new NaoAutenticadoException("sessão expirada"),
        new AggregateException(new RegraNegocioException("aviso embrulhado")),
        new TargetInvocationException(new NaoAutenticadoException("token inválido"))
    };

    public static TheoryData<Exception> ErrosReais => new()
    {
        new Exception("falha"),
        new InvalidOperationException("estado inválido"),
        new NullReferenceException(),
        new AggregateException(new TimeoutException("banco fora"))
    };

    [Theory]
    [MemberData(nameof(ExcecoesDeDominio))]
    public void EhErroReal_ExcecoesDeDominioNaoSaoErroReal(Exception ex)
    {
        Assert.False(LogErroService.EhErroReal(ex));
    }

    [Theory]
    [MemberData(nameof(ErrosReais))]
    public void EhErroReal_DemaisExcecoesSaoErroReal(Exception ex)
    {
        Assert.True(LogErroService.EhErroReal(ex));
    }

    [Fact]
    public void Desembrulhar_DeveRemoverAggregateETargetInvocationAninhados()
    {
        var real = new RegraNegocioException("mensagem real");
        var embrulhada = new AggregateException(new TargetInvocationException(new AggregateException(real)));

        Assert.Same(real, LogErroService.Desembrulhar(embrulhada));
    }

    [Fact]
    public void Desembrulhar_ExcecaoSemEmbrulhoOuAggregateSemInnerDevolveAPropria()
    {
        var simples = new InvalidOperationException("x");
        var aggregateVazia = new AggregateException();

        Assert.Same(simples, LogErroService.Desembrulhar(simples));
        Assert.Same(aggregateVazia, LogErroService.Desembrulhar(aggregateVazia));
    }

    [Fact]
    public void Registrar_DeveGravarLogErroComCodigoEParametrosMascarados()
    {
        var repositorio = Substitute.For<IRepositoryBase<LogErro>>();
        LogErro? gravado = null;
        repositorio.When(r => r.Insert(Arg.Any<LogErro>())).Do(c => gravado = c.Arg<LogErro>());
        var service = CriarLogErroService(repositorio);

        var codigo = service.Registrar(new AggregateException(new TimeoutException("banco fora")), new ContextoErro
        {
            UsuarioId = 7,
            Metodo = "POST",
            Rota = "/Usuarios/Editar",
            Parametros = new Dictionary<string, object?> { ["request"] = new { Nome = "Alice", Senha = "segredo" } }
        });

        Assert.NotNull(codigo);
        Assert.Equal(8, codigo!.Length);
        Assert.NotNull(gravado);
        Assert.Equal(codigo, gravado!.Codigo);
        Assert.Equal(7, gravado.UsuarioId);
        Assert.Equal(typeof(TimeoutException).FullName, gravado.TipoExcecao);
        Assert.Equal("banco fora", gravado.Mensagem);
        Assert.DoesNotContain("segredo", gravado.Parametros);
        Assert.Contains("***", gravado.Parametros);
    }

    [Fact]
    public void Registrar_FalhaAoGravarNaoDeveLancarEDevolveNull()
    {
        var repositorio = Substitute.For<IRepositoryBase<LogErro>>();
        repositorio.When(r => r.Insert(Arg.Any<LogErro>())).Do(_ => throw new InvalidOperationException("banco fora"));
        var service = CriarLogErroService(repositorio);

        var codigo = service.Registrar(new Exception("erro original"), new ContextoErro());

        Assert.Null(codigo);
    }

    [Fact]
    public void LogService_FalhaAoGravarAuditoriaNaoDerrubaOperacaoEVaiParaLogErro()
    {
        var repositorio = Substitute.For<IRepositoryBase<LogOperacoes>>();
        repositorio.When(r => r.Insert(Arg.Any<LogOperacoes>())).Do(_ => throw new InvalidOperationException("banco fora"));
        var logErro = Substitute.For<ILogErroService>();
        var auth = new AuthData(3, TipoUsuario.Administrador);

        var services = new ServiceCollection();
        services.AddSingleton(repositorio);
        var logService = new LogService(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), logErro);

        logService.InsereLog(auth, "Cancelou o agendamento 1.", "10.0.0.1");

        logErro.Received(1).RegistrarInterno(Arg.Is<Exception>(e => e.Message == "banco fora"), auth);
    }

    [Fact]
    public void LogService_DeveLimitarDescricaoEIp()
    {
        var repositorio = Substitute.For<IRepositoryBase<LogOperacoes>>();
        LogOperacoes? gravado = null;
        repositorio.When(r => r.Insert(Arg.Any<LogOperacoes>())).Do(c => gravado = c.Arg<LogOperacoes>());

        var services = new ServiceCollection();
        services.AddSingleton(repositorio);
        var logService = new LogService(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), Substitute.For<ILogErroService>());

        logService.InsereLog(new AuthData(3, TipoUsuario.Cliente), new string('x', 800), new string('9', 100), usuarioAlvoId: 8, antes: "{}", depois: "{}");

        Assert.NotNull(gravado);
        Assert.Equal(3, gravado!.UsuarioId);
        Assert.Equal(8, gravado.UsuarioAlvoId);
        Assert.Equal(500, gravado.Descricao.Length);
        Assert.Equal(64, gravado.Ip!.Length);
    }

    private static LogErroService CriarLogErroService(IRepositoryBase<LogErro> repositorio)
    {
        var services = new ServiceCollection();
        services.AddSingleton(repositorio);
        var scopeFactory = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
        return new LogErroService(scopeFactory, NullLogger<LogErroService>.Instance);
    }
}
