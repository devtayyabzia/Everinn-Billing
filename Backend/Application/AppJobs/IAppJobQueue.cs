namespace Billing.Application.AppJobs;

/// <summary>Queues work that runs after the request, and is tried again when it fails.</summary>
public interface IAppJobQueue
{
    /// <param name="startedByUserId">The admin who asked for it, saved as who linked the organization.</param>
    void QueueEverinnSetup(Guid organizationId, Guid? startedByUserId);

    /// <summary>Asks Polar some minutes from now whether an invoice was paid, after a card charge whose result is not known.</summary>
    void QueuePaymentCheck(Guid invoiceId);

    /// <summary>Tells Everinn that an organization's subscription or extras changed. Does nothing when it is not linked.</summary>
    void QueueEverinnSync(Guid organizationId);
}
