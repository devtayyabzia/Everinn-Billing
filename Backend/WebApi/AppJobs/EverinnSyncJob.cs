using Billing.Application.Services;
using Hangfire;

namespace Billing.WebApi.AppJobs;

/// <summary>
/// Asks Everinn to read a subscription again after it changed. A failed run is tried again later; Everinn also reads
/// every subscription once a day.
/// </summary>
[AutomaticRetry(Attempts = 5)]
public class EverinnSyncJob
{
    private readonly EverinnLinkService _links;

    public EverinnSyncJob(EverinnLinkService links)
    {
        _links = links;
    }

    public Task Run(Guid organizationId, CancellationToken cancellationToken)
        => _links.SyncAfterChange(organizationId, cancellationToken);
}
