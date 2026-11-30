using App.Application.Services;
using App.Domain.Interfaces.Application;
using Microsoft.Extensions.DependencyInjection;

namespace App.Application;

public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services)
    {
        services.AddTransient<ILoginService, LoginService>();
        services.AddTransient<IUsuariosService, UsuariosService>();
        services.AddTransient<IServicosService, ServicosService>();
        services.AddTransient<IAgendamentosService, AgendamentosService>();
        services.AddTransient<IParametrosService, ParametrosService>();
        services.AddTransient<IHorariosFixosService, HorariosFixosService>();
        services.AddTransient<IFuncionariosService, FuncionariosService>();

        // Logs
        services.AddTransient<ILogService, LogService>();
        services.AddTransient<ILogErroService, LogErroService>();
    }
}
