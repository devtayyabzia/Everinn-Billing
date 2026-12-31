namespace Billing.Application.Abstractions;

public sealed record PolarCustomer(string Id);

public sealed record PolarCheckoutSession(string Id, string Url);

/// <summary>An order in Polar for one of our invoices. Status is Polar's own: draft, pending, paid, refunded, void.</summary>
public sealed record PolarOrder(string Id, string Status, decimal TotalAmount, string Currency, string? CustomerId, DateTime CreatedAt)
{
    public bool IsPaid => Status == "paid";

    /// <summary>Polar settles a payment within minutes; one left pending for longer is not going to be paid.</summary>
    public bool IsBeingPaid(DateTime now) => Status == "pending" && CreatedAt > now.AddHours(-1);
}

public interface IPolarClient
{
    /// <summary>Gets the existing customer for this external id, or creates one if it doesn't exist yet.</summary>
    Task<PolarCustomer> GetOrCreateCustomerAsync(Guid organizationId, string organizationName, string ownerEmail, CancellationToken ct = default);

    /// <summary>Creates a one-time checkout session for the given customer and amount.</summary>
    Task<PolarCheckoutSession> CreateCheckoutAsync(string customerId, decimal amount, string currency, Guid invoiceId, string invoiceNumber, string successUrl, CancellationToken ct = default);

    /// <summary>
    /// Charges the customer's saved card for one invoice. A decline comes back as a failed result, and a charge whose
    /// result could not be learned as OutcomeUnknown. It throws only when the card was certainly not charged.
    /// </summary>
    Task<PolarChargeResult> ChargeOffSessionAsync(string customerId, decimal amount, string currency, Guid invoiceId, string invoiceNumber, CancellationToken ct = default);

    /// <summary>Every order in Polar that was made for this invoice, whether paid or not.</summary>
    Task<List<PolarOrder>> GetInvoiceOrdersAsync(Guid invoiceId, CancellationToken ct = default);

    /// <summary>True when Polar has at least one saved payment method for this customer.</summary>
    Task<bool> HasSavedPaymentMethodAsync(string customerId, CancellationToken ct = default);

    /// <summary>Verifies a Standard Webhooks HMAC-SHA256 signature and returns the raw body for further processing.</summary>
    bool VerifyWebhookSignature(string webhookId, string webhookTimestamp, string webhookSignature, string rawBody);
}
