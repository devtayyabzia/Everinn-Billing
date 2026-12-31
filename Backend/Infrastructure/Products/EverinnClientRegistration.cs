using Billing.Application.Abstractions;
using Billing.Application.Config;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Billing.Infrastructure.Products;

public static class EverinnClientRegistration
{
    public const int MaxRetries = 2;

    private const string ReadPipeline = "read";
    private const string SyncPipeline = "sync";

    public static IHttpClientBuilder AddEverinnClient(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<EverinnConfig>()
            .Bind(configuration.GetSection("Products:Suites"))
            .Validate(everinn => everinn.IsValid, "Products:Suites needs BaseUrl (the absolute http(s) address of Everinn) and SigningSecret.")
            .ValidateOnStart();

        // The longest wait for an answer, with every retry included.
        var client = services.AddHttpClient<IEverinnClient, EverinnClient>(http => http.Timeout = TimeSpan.FromSeconds(20));

        client.AddResilienceHandler("everinn", (pipeline, context) =>
        {
            if (context.InstanceName == SyncPipeline)
                AddSyncStrategies(pipeline);
            else
                AddReadStrategies(pipeline);
        }).SelectPipelineBy(_ => request => request.Method == HttpMethod.Post ? SyncPipeline : ReadPipeline);
        return client;
    }

    #region Private helpers

    // Retries when Everinn can't be reached, is too slow, or answers 5xx, 408 or 429. Safe because these calls only read.
    private static void AddReadStrategies(ResiliencePipelineBuilder<HttpResponseMessage> pipeline)
    {
        pipeline.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = MaxRetries,
            Delay = TimeSpan.FromMilliseconds(500),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true
        });
        // Added after the retry, so it limits each attempt and not all of them together.
        pipeline.AddTimeout(TimeSpan.FromSeconds(4));
    }

    // A sync is a round trip: Everinn calls billing back, giving it 10 seconds, before it answers. So each attempt waits
    // longer than that, and only a call that never reached Everinn is sent again: a slow or failed sync was already
    // started there, and sending it again would only queue more calls back to billing.
    private static void AddSyncStrategies(ResiliencePipelineBuilder<HttpResponseMessage> pipeline)
    {
        pipeline.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = MaxRetries,
            Delay = TimeSpan.FromMilliseconds(500),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            ShouldHandle = arguments => ValueTask.FromResult(arguments.Outcome.Exception is HttpRequestException)
        });
        pipeline.AddTimeout(TimeSpan.FromSeconds(15));
    }

    #endregion
}
