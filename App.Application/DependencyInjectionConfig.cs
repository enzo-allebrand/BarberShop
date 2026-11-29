using App.Application.Services;
using App.Domain.Interfaces.Application;
using Microsoft.Extensions.DependencyInjection;

namespace App.Application;

public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services)
    {
        services.AddScoped<IUsuariosService, UsuariosService>();
        services.AddScoped<IServicosService, ServicosService>();
        services.AddScoped<IAgendamentosService, AgendamentosService>();
        services.AddScoped<IParametrosService, ParametrosService>();
        services.AddScoped<IHorariosFixosService, HorariosFixosService>();
        services.AddScoped<IFuncionariosService, FuncionariosService>();
    }
}
