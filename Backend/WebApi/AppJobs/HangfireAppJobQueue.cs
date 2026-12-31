using Billing.Application.AppJobs;
using Hangfire;

namespace Billing.WebApi.AppJobs;

public class HangfireAppJobQueue : IAppJobQueue
{
    private readonly IBackgroundJobClient _jobs;

    public HangfireAppJobQueue(IBackgroundJobClient jobs)
    {
        _jobs = jobs;
    }

    public void QueueEverinnSetup(Guid organizationId, Guid? startedByUserId)
        => _jobs.Enqueue<SuitesSetupJob>(job => job.Run(organizationId, startedByUserId, CancellationToken.None));
}
