using Microsoft.Extensions.DependencyInjection;
using WealthFlow.API.Modules.Documents.Configuration;
using WealthFlow.API.Modules.Documents.Services;

namespace WealthFlow.API.Configuration;

public static class StorageConfiguration
{
    public static IServiceCollection AddStorageConfiguration(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LocalStorageOptions>(configuration.GetSection(LocalStorageOptions.SectionName));
        services.AddScoped<IFileStorageService, LocalFileStorageService>();

        return services;
    }
}