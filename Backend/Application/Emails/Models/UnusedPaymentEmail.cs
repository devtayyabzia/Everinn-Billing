namespace Billing.Application.Emails;

/// <summary>Sent to our own company address when a customer paid online for an invoice that could not use the money. Template: UnusedPayment.razor.</summary>
public sealed record UnusedPaymentEmail(string OrganizationName, string InvoiceNumber, string Amount, string OrderId, string Reason) : IEmailModel;
