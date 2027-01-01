using Billing.Application.AppJobs;
using Hangfire;

namespace Billing.WebApi.AppJobs;

public class HangfireAppJobQueue : IAppJobQueue
{
    // Long enough for a charge that was still running to end.
    // One request can save a subscription several times; a short wait lets it finish first.
    private static readonly TimeSpan SyncDelay = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PaymentCheckDelay = TimeSpan.FromMinutes(15);

    private readonly IBackgroundJobClient _jobs;

    public HangfireAppJobQueue(IBackgroundJobClient jobs)
    {
        _jobs = jobs;
    }

    public void QueueEverinnSetup(Guid organizationId, Guid? startedByUserId)
        => _jobs.Enqueue<SuitesSetupJob>(job => job.Run(organizationId, startedByUserId, CancellationToken.None));

    public void QueueEverinnSync(Guid organizationId)
        => _jobs.Schedule<EverinnSyncJob>(job => job.Run(organizationId, CancellationToken.None), SyncDelay);

    public void QueuePaymentCheck(Guid invoiceId)
        => _jobs.Schedule<PaymentCheckJob>(job => job.Run(invoiceId, CancellationToken.None), PaymentCheckDelay);
}
