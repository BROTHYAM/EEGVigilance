using EEGVigilance.Repositories.Interfaces;
using EEGVigilance.Repositories.Mongo;
using Microsoft.Extensions.DependencyInjection;

namespace EEGVigilance.Repositories;

public static class RepositoriesServiceCollectionExtensions
{
    public static IServiceCollection AddEegVigilanceRepositories(this IServiceCollection services)
    {
        services.AddScoped<IDatasetRepository, MongoDatasetRepository>();
        services.AddScoped<IRecordingRepository, MongoRecordingRepository>();
        services.AddScoped<IPerclosRepository, MongoPerclosRepository>();
        services.AddScoped<IEegRepository, MongoEegRepository>();
        services.AddScoped<IDashboardRepository, MongoDashboardRepository>();
        return services;
    }
}
