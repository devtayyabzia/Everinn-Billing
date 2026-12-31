using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public interface IWebhookEventRepository : IGenericRepository<BillingWebhookEvent>
{
    /// <summary>True only when the event was handled. One that failed is handled again when the gateway sends it again.</summary>
    Task<bool> IsAlreadyProcessedAsync(string gatewayCode, string externalEventId, CancellationToken ct = default);

    /// <summary>
    /// Saves how handling the event ended, on the row of an earlier failed try if there is one. Anything else still
    /// unsaved is dropped first: a payment that failed halfway must never be saved together with its error.
    /// </summary>
    Task SaveResultAsync(BillingWebhookEvent webhookEvent, CancellationToken ct = default);

    /// <summary>Forgets every unsaved change.</summary>
    void DiscardChanges();
}
