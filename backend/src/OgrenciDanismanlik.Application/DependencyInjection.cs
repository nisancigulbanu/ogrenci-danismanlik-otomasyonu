using Microsoft.Extensions.DependencyInjection;
using OgrenciDanismanlik.Application.Students;

namespace OgrenciDanismanlik.Application;

public static class DependencyInjection
{
    /// <summary>
    /// İş kuralı servislerini kaydeder. Servisler eklendikçe burada tanımlanır.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IStudentAccessPolicy, StudentAccessPolicy>();
        services.AddScoped<IStudentQueryService, StudentQueryService>();
        return services;
    }
}
