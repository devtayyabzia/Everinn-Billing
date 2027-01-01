using Billing.Application.AppJobs;

namespace Billing.WebApi.AppJobs;

public static class AppJobsExtensions
{
    public static IServiceCollection AddAppJobs(this IServiceCollection services)
    {
        services.AddScoped<IAppJobQueue, HangfireAppJobQueue>();
        services.AddScoped<SuitesSetupJob>();
        services.AddScoped<EverinnSyncJob>();
        services.AddScoped<PaymentCheckJob>();
        return services;
    }
}
