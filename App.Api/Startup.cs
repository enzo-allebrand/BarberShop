using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using App.Api.Auth;
using App.Api.Erros;
using App.Api.Workers;
using App.Domain.DTO;
using App.Domain.DTO.Auth;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Interfaces.Repositories;
using App.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace App.Api;

public class Startup
{
    // Nomes das políticas de rate limit usadas em [EnableRateLimiting(...)].
    public const string PoliticaLogin = "login";
    public const string PoliticaAgendamento = "agendamento";

    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _env;

    public Startup(IConfiguration configuration, IWebHostEnvironment env)
    {
        _configuration = configuration;
        _env = env;
    }

    public void ConfigureServices(IServiceCollection services)
    {
        var connectionString = _configuration.GetConnectionString("DefaultConnection")
                               ?? throw new InvalidOperationException("Connection string 'DefaultConnection' não configurada.");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        // LogErroActionFilter: parâmetros da action para o log de erros + tratamento da exceção (ErroApi).
        // RenovarTokenFilter: sessão deslizante (token renovado em toda resposta autenticada, até o teto de 12h).
        services.AddControllers(options =>
            {
                options.Filters.Add<LogErroActionFilter>();
                options.Filters.Add<RenovarTokenFilter>();
            })
            .AddJsonOptions(x => x.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase)
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = context =>
                {
                    var primeiroErro = context.ModelState.Values
                                           .SelectMany(v => v.Errors)
                                           .Select(e => e.ErrorMessage)
                                           .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                                       ?? "Dados inválidos. Verifique os campos preenchidos.";

                    return new BadRequestObjectResult(RetornoApi.Aviso(primeiroErro));
                };
            });
        services.AddTransient<ErroApi>();

        ConfigureAuthorization(services);
        ConfigureRateLimiting(services);
        ConfigureCors(services);

        services.AddEndpointsApiExplorer();
        services.AddOpenApi();
        services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");
        services.AddHostedService<AgendadorFixoWorker>();

        Persistence.DependencyInjectionConfig.Inject(services);
        Application.DependencyInjectionConfig.Inject(services);
    }

    public void Configure(IApplicationBuilder app)
    {
        // Exceção fora das actions (middleware, eventos do JwtBearer) cai no ErrorController.
        app.UseExceptionHandler("/error");

        if (_env.IsDevelopment())
        {
            app.UseHttpsRedirection();
        }
        else
        {
            app.UseHsts();
        }

        // Cabeçalhos de segurança em todas as respostas.
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers["Content-Security-Policy"] = "frame-ancestors 'none'";
            await next();
        });

        app.UseRouting();
        // CORS antes do rate limiter: garante os cabeçalhos Access-Control-* também nas respostas 429.
        app.UseCors("WebClient");
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
            endpoints.MapHealthChecks("/health").AllowAnonymous();

            if (_env.IsDevelopment())
            {
                endpoints.MapOpenApi();
            }
        });
    }

    private void ConfigureAuthorization(IServiceCollection services)
    {
        var secao = _configuration.GetSection(JwtIssuerOptions.SecaoConfiguracao);
        var secret = secao["Secret"]
                     ?? throw new InvalidOperationException("Configuração 'Jwt:Secret' não definida.");

        if (Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("A chave 'Jwt:Secret' deve possuir pelo menos 32 bytes.");
        }

        // Repositório público: valores de exemplo (SUBSTITUA_..., troque...) são conhecidos e permitiriam forjar tokens.
        if (!_env.IsDevelopment() && (secret.Contains("SUBSTITUA", StringComparison.OrdinalIgnoreCase)
                                      || secret.Contains("troque", StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Configure uma chave real em 'Jwt:Secret' (variável de ambiente Jwt__Secret) antes de executar em produção.");
        }

        var jwtOptions = new JwtIssuerOptions
        {
            Issuer = secao["Issuer"] ?? "BarberShop.Api",
            Audience = secao["Audience"] ?? "BarberShop.Web",
            ValidFor = TimeSpan.FromMinutes(int.TryParse(secao["ExpirationMinutes"], out var minutos) && minutos > 0 ? minutos : 480),
            SessaoMaxima = TimeSpan.FromHours(int.TryParse(secao["SessaoMaximaHoras"], out var horas) && horas > 0 ? horas : 12),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), SecurityAlgorithms.HmacSha256)
        };

        services.Configure<JwtIssuerOptions>(options =>
        {
            options.Issuer = jwtOptions.Issuer;
            options.Audience = jwtOptions.Audience;
            options.ValidFor = jwtOptions.ValidFor;
            options.SessaoMaxima = jwtOptions.SessaoMaxima;
            options.SigningCredentials = jwtOptions.SigningCredentials;
        });

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // Mantém "sub" e "Permissao" com os nomes originais (lidos por AuthData/policies).
                options.MapInboundClaims = false;
                options.TokenValidationParameters = jwtOptions.ParametrosValidacao();
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = ValidarUsuarioDoToken,
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await EscreverRetorno(context.Response, StatusCodes.Status401Unauthorized,
                            RetornoApi.Erro("Autenticação obrigatória. Faça login para continuar."));
                    },
                    OnForbidden = context => EscreverRetorno(context.Response, StatusCodes.Status403Forbidden,
                        RetornoApi.AcessoNegado("Você não tem permissão para realizar esta operação."))
                };
            });

        // Uma policy por perfil (claim "Permissao" = nome do enum): [Authorize(Policy = nameof(TipoUsuario.Administrador))].
        services.AddAuthorization(options =>
        {
            foreach (var permissao in Enum.GetValues<TipoUsuario>())
            {
                options.AddPolicy(permissao.ToString(), policy => policy.RequireClaim(JwtIssuerOptions.ClaimPermissao, permissao.ToString()));
            }
        });
    }

    // O token vale até expirar, mas o usuário pode ter sido removido, inativado ou mudado de perfil
    // depois do login: confere no banco a cada requisição autenticada.
    private static async Task ValidarUsuarioDoToken(TokenValidatedContext context)
    {
        AuthData auth;
        try
        {
            auth = JwtIssuerOptions.GetAuthData(context.Principal!);
        }
        catch (Exception)
        {
            context.Fail("Token inválido.");
            return;
        }

        var permissaoClaim = context.Principal!.FindFirst(JwtIssuerOptions.ClaimPermissao)?.Value;
        if (permissaoClaim != auth.Permissao.ToString())
        {
            context.Fail("Token inválido.");
            return;
        }

        var usuarios = context.HttpContext.RequestServices.GetRequiredService<IRepositoryBase<Usuarios>>();
        var estado = await usuarios
            .Query(u => u.Id == auth.IdUsuario)
            .Select(u => new
            {
                u.IsAdmin,
                FuncionarioAtivo = u.Funcionario != null ? (bool?)u.Funcionario.Ativo : null
            })
            .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

        if (estado is null || estado.FuncionarioAtivo is false)
        {
            context.Fail("Usuário inativo ou removido.");
            return;
        }

        if (auth.EhAdministrador != estado.IsAdmin)
        {
            context.Fail("Permissões alteradas. Faça login novamente.");
        }
    }

    // Rate limiting: limite global por IP (fallback) + políticas estritas para login/cadastro e para a
    // solicitação de agendamento anônima (anti força-bruta e spam).
    private static void ConfigureRateLimiting(IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, cancellationToken) => new ValueTask(EscreverRetorno(
                context.HttpContext.Response,
                StatusCodes.Status429TooManyRequests,
                RetornoApi.Aviso("Muitas tentativas em sequência. Aguarde um instante e tente novamente."),
                cancellationToken));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(Ip(httpContext), _ => JanelaPorMinuto(180)));

            options.AddPolicy(PoliticaLogin, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter($"{PoliticaLogin}:{Ip(httpContext)}", _ => JanelaPorMinuto(15)));

            options.AddPolicy(PoliticaAgendamento, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter($"{PoliticaAgendamento}:{Ip(httpContext)}", _ => JanelaPorMinuto(20)));
        });
    }

    // Origens permitidas (App.Web). "Cors:AllowedOrigins" no appsettings/variáveis; em dev, localhost.
    private void ConfigureCors(IServiceCollection services)
    {
        var allowedOrigins = _configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (allowedOrigins.Length == 0 && _env.IsDevelopment())
        {
            allowedOrigins = ["http://localhost:5175", "https://localhost:7280"];
        }

        services.AddCors(options =>
        {
            options.AddPolicy("WebClient", policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy
                        .WithOrigins(allowedOrigins)
                        .WithHeaders("Authorization", "Content-Type", "Accept", "X-Requested-With")
                        .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS");
                }
            });
        });
    }

    private static string Ip(HttpContext httpContext)
        => httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";

    private static FixedWindowRateLimiterOptions JanelaPorMinuto(int limite)
        => new() { PermitLimit = limite, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 };

    private static Task EscreverRetorno(HttpResponse response, int statusCode, RetornoApi retorno, CancellationToken cancellationToken = default)
    {
        response.StatusCode = statusCode;
        response.ContentType = "application/json; charset=utf-8";
        return response.WriteAsync(JsonSerializer.Serialize(retorno), cancellationToken);
    }
}
