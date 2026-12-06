using Microsoft.Extensions.DependencyInjection;

namespace Tellurian.Trains.Dispatch.Client.Services;

internal static class DispatchApiExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddDispatchApi(Uri serverAddress)
        {
            services.AddScoped(_ => new HttpClient { BaseAddress = serverAddress });
            services.AddScoped<IDispatchApi, DispatchApi>();
            return services;
        }
    }
}
