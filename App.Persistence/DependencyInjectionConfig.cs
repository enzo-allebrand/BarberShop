using App.Domain.Interfaces.Repositories;
using App.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace App.Persistence;

public static class DependencyInjectionConfig
{
    public static void Inject(IServiceCollection services)
    {
        services.AddScoped(typeof(IRepositoryBase<>), typeof(RepositoryBase<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
    }
}
