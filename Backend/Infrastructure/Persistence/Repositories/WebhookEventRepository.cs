using Billing.Application.Abstractions;
using Billing.Core.Domain.Entities.Billing;
using Billing.Infrastructure.Injectors;
using Microsoft.EntityFrameworkCore;

namespace Billing.Infrastructure.Persistence.Repositories;

public sealed class WebhookEventRepository : GenericRepository<BillingWebhookEvent>, IWebhookEventRepository
{
    public WebhookEventRepository(BaseInjector<BillingWebhookEvent> baseInjector) : base(baseInjector)
    {
    }

    public Task<bool> IsAlreadyProcessedAsync(string gatewayCode, string externalEventId, CancellationToken ct = default)
        => _context.BillingWebhookEvents
            .AnyAsync(e => e.GatewayCode == gatewayCode && e.ExternalEventId == externalEventId && e.ProcessedAt != null, ct);

    public async Task SaveResultAsync(BillingWebhookEvent webhookEvent, CancellationToken ct = default)
    {
        DiscardChanges();
        var earlier = await _context.BillingWebhookEvents
            .SingleOrDefaultAsync(e => e.GatewayCode == webhookEvent.GatewayCode && e.ExternalEventId == webhookEvent.ExternalEventId, ct);
        if (earlier == null)
        {
            _context.BillingWebhookEvents.Add(webhookEvent);
        }
        else
        {
            earlier.BillingInvoiceId = webhookEvent.BillingInvoiceId;
            earlier.ProcessedAt = webhookEvent.ProcessedAt;
            earlier.Error = webhookEvent.Error;
        }
        await _context.SaveChangesAsync(ct);
    }

    public void DiscardChanges() => _context.ChangeTracker.Clear();
}

