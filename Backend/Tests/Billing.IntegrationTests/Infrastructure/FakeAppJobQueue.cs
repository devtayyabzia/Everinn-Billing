using System.Collections.Concurrent;
using Billing.Application.AppJobs;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>Records what would be queued. Tests run the work themselves, so its result is known before they check it.</summary>
public sealed class FakeAppJobQueue : IAppJobQueue
{
    public ConcurrentQueue<(Guid OrganizationId, Guid? StartedByUserId)> EverinnSetups { get; } = new();
    public ConcurrentQueue<Guid> PaymentChecks { get; } = new();
    public ConcurrentQueue<Guid> EverinnSyncs { get; } = new();

    public void QueueEverinnSetup(Guid organizationId, Guid? startedByUserId) => EverinnSetups.Enqueue((organizationId, startedByUserId));
    public void QueuePaymentCheck(Guid invoiceId) => PaymentChecks.Enqueue(invoiceId);
    public void QueueEverinnSync(Guid organizationId) => EverinnSyncs.Enqueue(organizationId);
}
