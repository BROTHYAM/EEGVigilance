using Microsoft.Extensions.DependencyInjection;
using Refit;

namespace EEGVigilance.ApiClient;

public static class ApiClientServiceCollectionExtensions
{
    public static IHttpClientBuilder AddEegVigilanceApiClient(
        this IServiceCollection services,
        Uri baseAddress)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);

        return services
            .AddRefitGeneratedClient<IEegVigilanceApi>(ApiJsonSerializerContext.Default)
            .ConfigureHttpClient(client => client.BaseAddress = baseAddress);
    }
}
