using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Abstractions;

public enum PaymentSaveResult
{
    Saved,
    ReferenceUsed,
    /// <summary>The invoice or subscription changed since it was read, such as a second payment of the same invoice.</summary>
    InvoiceChanged
}

public interface IPaymentRepository : IGenericRepository<BillingInvoicePayment>
{
    /// <summary>Adds the payment and saves it with everything else changed in this request.</summary>
    Task<PaymentSaveResult> SaveRecordedAsync(BillingInvoicePayment payment, CancellationToken cancellationToken = default);

    /// <summary>Adds a payment its invoice did not need, together with the money it makes us owe.</summary>
    Task<PaymentSaveResult> SaveCreditedAsync(BillingInvoicePayment payment, CustomerBalanceEntry credit, CancellationToken cancellationToken = default);
}
