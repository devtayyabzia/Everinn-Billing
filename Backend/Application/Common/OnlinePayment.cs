using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Common;

/// <summary>A payment an online gateway says it received. The amount is what the customer really paid, tax included; empty when the gateway did not say.</summary>
public sealed record OnlinePayment(string OrderId, DateTime PaidAt, decimal? Amount, Currency? Currency)
{
    /// <summary>Gateways send amounts in the smallest unit (1234.56 is 123456) and currencies as lower-case codes.</summary>
    public static OnlinePayment FromMinorUnits(string orderId, DateTime paidAt, long? amount, string? currency)
        => new(orderId, paidAt, amount / 100m, ParseCurrency(currency));

    public static Currency? ParseCurrency(string? code)
        => Enum.TryParse<Currency>(code, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && parsed != Core.Domain.Entities.Billing.Currency.NA ? parsed : null;
}
