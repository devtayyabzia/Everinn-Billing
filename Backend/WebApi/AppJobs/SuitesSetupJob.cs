using Billing.Application.AppJobs;
using Hangfire;

namespace Billing.WebApi.AppJobs;

/// <summary>
/// What Hangfire runs to set up a new organization in Everinn. A failed run is tried again later: the setup is safe to
/// repeat, because Everinn answers with the organization it already made for billing's id.
/// </summary>
[AutomaticRetry(Attempts = 5)]
// Keeps its old name: Hangfire stores it with queued jobs, and a renamed class could not run them.
public class SuitesSetupJob
{
    private readonly EverinnSetupService _setup;

    public SuitesSetupJob(EverinnSetupService setup)
    {
        _setup = setup;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public Task Run(Guid organizationId, Guid? startedByUserId, CancellationToken cancellationToken)
        => _setup.SetUpAsync(organizationId, startedByUserId, cancellationToken);
}
