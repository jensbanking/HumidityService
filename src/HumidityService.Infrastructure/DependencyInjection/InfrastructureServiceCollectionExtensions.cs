using Azure.Communication.Email;
using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using HumidityService.Application.Interfaces;
using HumidityService.Infrastructure.Configuration;
using HumidityService.Infrastructure.Email;
using HumidityService.Infrastructure.ExternalApis.Danfoss;
using HumidityService.Infrastructure.ExternalApis.OpenMeteo;
using HumidityService.Infrastructure.Persistence.Dwh;
using HumidityService.Infrastructure.Resilience;
using HumidityService.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;

namespace HumidityService.Infrastructure.DependencyInjection;

/// <summary>
/// Registers Infrastructure-layer services (external API clients, blob storage, configuration) with the DI container.
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>Adds Infrastructure-layer services required for climate data ingestion.</summary>
    public static IServiceCollection AddHumidityInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DanfossApiOptions>(configuration.GetSection(DanfossApiOptions.SectionName));
        services.Configure<OpenMeteoApiOptions>(configuration.GetSection(OpenMeteoApiOptions.SectionName));
        services.Configure<ClimateStorageOptions>(configuration.GetSection(ClimateStorageOptions.SectionName));

        services.AddSingleton<ILocationProvider>(sp => new ConfigurationLocationProvider(sp.GetRequiredService<IConfiguration>()));

        // Managed Identity in Azure; falls back to the developer's Azure CLI/Visual Studio login locally.
        services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());

        services.AddSingleton(sp => BlobServiceClientFactory.Create(
            sp.GetRequiredService<IOptions<ClimateStorageOptions>>().Value,
            sp.GetRequiredService<TokenCredential>()));
        services.AddSingleton<IRawClimateBlobStorage, BlobRawClimateStorage>();
        services.AddSingleton<IHumidityAlertStateStore, BlobHumidityAlertStateStore>();
        services.AddSingleton<IClimateBlobReader, BlobClimateReader>();
        services.AddSingleton(sp => ConfigurationWarehouseSyncSettings.Create(sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<IClimateWarehouse, EfClimateWarehouse>();

        services.AddSingleton(sp => ConfigurationHumidityAlertSettings.Create(sp.GetRequiredService<IConfiguration>()));
        services.Configure<AcsEmailOptions>(options =>
        {
            options.Endpoint = configuration["CommunicationServices:Endpoint"];
            options.SenderAddress = configuration[$"{ConfigurationHumidityAlertSettings.SectionName}:SenderAddress"];
        });
        services.AddSingleton<IEmailSender>(sp => new AcsEmailSender(
            sp.GetRequiredService<IOptions<AcsEmailOptions>>(),
            endpoint => new EmailClient(endpoint, sp.GetRequiredService<TokenCredential>(), AzureRetryPipeline.WithoutSdkRetries(new EmailClientOptions()))));

        // The connection string is read when the context is first resolved, so hosts that never touch the
        // warehouse don't need one.
        services.AddDbContext<HumidityDwhContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>()[HumidityDwhSqlServer.ConnectionStringKey];
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"'{HumidityDwhSqlServer.ConnectionStringKey}' is not configured; the data warehouse can't be reached.");
            }

            HumidityDwhSqlServer.Configure(options, connectionString);
        });

        services.AddHttpClient<IDanfossAuthClient, DanfossAuthClient>((sp, client) =>
            {
                client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<DanfossApiOptions>>().Value.BaseUrl);
            })
            .AddPolicyHandler(GetRetryPolicy());

        services.AddHttpClient<IDanfossClimateApiClient, DanfossClimateApiClient>((sp, client) =>
            {
                client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<DanfossApiOptions>>().Value.BaseUrl);
            })
            .AddPolicyHandler(GetRetryPolicy());

        services.AddHttpClient<IOpenMeteoApiClient, OpenMeteoApiClient>((sp, client) =>
            {
                client.BaseAddress = new Uri(sp.GetRequiredService<IOptions<OpenMeteoApiOptions>>().Value.BaseUrl);
            })
            .AddPolicyHandler(GetRetryPolicy());

        return services;
    }

    private static IAsyncPolicy<HttpResponseMessage> GetRetryPolicy() =>
        HttpPolicyExtensions
            .HandleTransientHttpError()
            .WaitAndRetryAsync(3, retryAttempt => TimeSpan.FromSeconds(Math.Pow(2, retryAttempt)));
}
