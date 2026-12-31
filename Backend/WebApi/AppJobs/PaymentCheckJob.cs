using Billing.Application.Services;
using Hangfire;

namespace Billing.WebApi.AppJobs;

/// <summary>
/// What Hangfire runs after a card charge whose result is not known. It fails, and is tried again later, while Polar
/// does not answer or is still taking the payment. Safe to repeat: a payment counts once.
/// </summary>
[AutomaticRetry(Attempts = 10)]
public class PaymentCheckJob
{
    private readonly PolarPaymentService _payments;

    public PaymentCheckJob(PolarPaymentService payments)
    {
        _payments = payments;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public Task Run(Guid invoiceId, CancellationToken cancellationToken)
        => _payments.CheckUnknownChargeAsync(invoiceId, cancellationToken);
}
