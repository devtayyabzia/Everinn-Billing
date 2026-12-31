using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Billing.Core.Domain.Entities.Emails;
using Billing.Infrastructure.Persistence;
using Billing.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Billing.IntegrationTests.Organizations.CreateOrganizationTests;

namespace Billing.IntegrationTests.Subscriptions;

// Each test sends what Polar would send to the webhook address. The fake Polar client accepts every signature.
[Collection(ApiCollection.Name)]
public class PolarWebhookTests
{
    private readonly BillingApiFactory _factory;

    public PolarWebhookTests(BillingApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task APaymentOfAnUnknownInvoice_IsRecordedAsFailed_AndNotAskedForAgain()
    {
        var eventId = NewEventId();

        using var response = await SendOrderPaidAsync(eventId, Guid.NewGuid(), "order_unknown");

        // Sending it again could never work, so Polar gets a normal answer.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await ReadEventAsync(eventId);
        Assert.Null(saved.ProcessedAt);
        Assert.NotNull(saved.Error);
    }

    [Fact]
    public async Task APaymentThatCouldNotBeSaved_IsRefused_AndAppliedWhenPolarSendsItAgain()
    {
        var invoice = await OpenInvoiceAsync();
        var (eventId, orderId) = (NewEventId(), NewOrderId());

        await ExecuteAsync("""ALTER TABLE "EmailOutbox" ADD CONSTRAINT "TestFailure" CHECK ("Subject" NOT LIKE 'Payment received%') NOT VALID""");
        try
        {
            using var failed = await SendOrderPaidAsync(eventId, invoice.Id, orderId);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        }
        finally
        {
            await ExecuteAsync("""ALTER TABLE "EmailOutbox" DROP CONSTRAINT "TestFailure" """);
        }

        Assert.Equal(InvoiceStatus.Open, (await ReadInvoiceAsync(invoice.Id)).Status);
        Assert.Empty(await ReadPaymentsAsync(invoice.Id));
        var recorded = await ReadEventAsync(eventId);
        Assert.Null(recorded.ProcessedAt);
        Assert.NotNull(recorded.Error);

        using var resent = await SendOrderPaidAsync(eventId, invoice.Id, orderId);

        Assert.Equal(HttpStatusCode.OK, resent.StatusCode);
        Assert.Equal(InvoiceStatus.Paid, (await ReadInvoiceAsync(invoice.Id)).Status);
        Assert.Equal(orderId, Assert.Single(await ReadPaymentsAsync(invoice.Id)).ExternalPaymentId);
        recorded = await ReadEventAsync(eventId);
        Assert.NotNull(recorded.ProcessedAt);
        Assert.Null(recorded.Error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheSameOrderSentTwice_IsPaidOnce(bool sameEvent)
    {
        var invoice = await OpenInvoiceAsync();
        var (eventId, orderId) = (NewEventId(), NewOrderId());

        (await SendOrderPaidAsync(eventId, invoice.Id, orderId)).EnsureSuccessStatusCode();
        (await SendOrderPaidAsync(sameEvent ? eventId : NewEventId(), invoice.Id, orderId)).EnsureSuccessStatusCode();

        Assert.Single(await ReadPaymentsAsync(invoice.Id));
        Assert.Empty(await ReadCreditsAsync(invoice.Id));
        Assert.Single(await ReadEmailsAsync(invoice.Id), email => email.Subject.StartsWith("Payment received"));
    }

    [Fact]
    public async Task ASecondOrderForAPaidInvoice_IsKeptAsMoneyWeOwe_AndTheTeamIsTold()
    {
        var invoice = await OpenInvoiceAsync();
        await SetCompanyEmailAsync("team@billing.test");
        var secondOrder = NewOrderId();
        (await SendOrderPaidAsync(NewEventId(), invoice.Id, NewOrderId())).EnsureSuccessStatusCode();

        (await SendOrderPaidAsync(NewEventId(), invoice.Id, secondOrder, totalAmount: 123_456)).EnsureSuccessStatusCode();
        // The same second order again, as another event, must not be counted twice.
        (await SendOrderPaidAsync(NewEventId(), invoice.Id, secondOrder, totalAmount: 123_456)).EnsureSuccessStatusCode();

        Assert.Equal(InvoiceStatus.Paid, (await ReadInvoiceAsync(invoice.Id)).Status);
        var payments = await ReadPaymentsAsync(invoice.Id);
        Assert.Equal(2, payments.Count);
        Assert.Single(payments, payment => payment.Status == PaymentStatus.Succeeded);
        var extra = Assert.Single(payments, payment => payment.ExternalPaymentId == secondOrder);
        Assert.Equal(1234.56m, extra.Amount);
        var credit = Assert.Single(await ReadCreditsAsync(invoice.Id));
        Assert.Equal((invoice.TenantId, 1234.56m, invoice.Currency), (credit.TenantId, credit.Amount, credit.Currency));

        var email = Assert.Single(await ReadEmailsAsync(invoice.Id), item => item.ToEmail == "team@billing.test");
        Assert.Contains(secondOrder, email.HtmlBody);

        var admin = await _factory.CreateSystemAdminClientAsync();
        var ledger = await DataAsync(await admin.PostAsJsonAsync($"/api/admin/organizations/{invoice.TenantId}/ledger/list", new { pageNumber = 1, pageSize = 50 }));
        var entry = Assert.Single(ledger.GetProperty("items").EnumerateArray(), item => item.GetProperty("type").GetString() == "Credit");
        Assert.Contains(secondOrder, entry.GetProperty("detail").GetString());
        // What the invoice needed was paid once; the rest is not income.
        Assert.Equal(invoice.Total, ledger.GetProperty("totalPaid").GetDecimal());
        Assert.Equal(0m, ledger.GetProperty("balanceOwed").GetDecimal());
    }

    [Theory]
    [InlineData(InvoiceStatus.Expired)]
    [InlineData(InvoiceStatus.Cancelled)]
    public async Task APaymentOfAClosedInvoice_IsKeptAsMoneyWeOwe_AndTheInvoiceStaysClosed(InvoiceStatus status)
    {
        var invoice = await OpenInvoiceAsync();
        await UpdateInvoiceAsync(invoice.Id, status);

        using var response = await SendOrderPaidAsync(NewEventId(), invoice.Id, NewOrderId());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(status, (await ReadInvoiceAsync(invoice.Id)).Status);
        // Without an amount from Polar, the invoice's own total is used.
        Assert.Equal(invoice.Total, Assert.Single(await ReadCreditsAsync(invoice.Id)).Amount);
        Assert.DoesNotContain(await ReadPaymentsAsync(invoice.Id), payment => payment.Status == PaymentStatus.Succeeded);
    }

    #region Private helpers

    private static string NewEventId() => $"evt_{Guid.NewGuid():N}";
    private static string NewOrderId() => $"order_{Guid.NewGuid():N}";

    private async Task<HttpResponseMessage> SendOrderPaidAsync(string eventId, Guid invoiceId, string orderId, long? totalAmount = null)
    {
        var body = JsonSerializer.Serialize(new
        {
            type = "order.paid",
            data = new { id = orderId, total_amount = totalAmount, created_at = DateTime.UtcNow, metadata = new { invoice_id = invoiceId } }
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/webhooks/polar") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.Add("webhook-id", eventId);
        return await _factory.CreateClient().SendAsync(request);
    }

    private async Task<BillingInvoice> OpenInvoiceAsync()
    {
        var admin = await _factory.CreateSystemAdminClientAsync();
        var planId = await PublishedPlanAsync(_factory, admin);
        using var response = await admin.PostAsJsonAsync("/api/admin/organizations", Request(planId, "Webhook Co", NewEmail(), []));
        var organizationId = (await DataAsync(response)).GetProperty("id").GetGuid();
        return await ReadAsync(context => context.BillingInvoices.IgnoreQueryFilters().AsNoTracking().Where(invoice => invoice.TenantId == organizationId).SingleAsync());
    }

    private Task<BillingInvoice> ReadInvoiceAsync(Guid id)
        => ReadAsync(context => context.BillingInvoices.IgnoreQueryFilters().AsNoTracking().SingleAsync(invoice => invoice.Id == id));

    private Task<List<BillingInvoicePayment>> ReadPaymentsAsync(Guid invoiceId)
        => ReadAsync(context => context.BillingInvoicePayments.IgnoreQueryFilters().AsNoTracking().Where(payment => payment.BillingInvoiceId == invoiceId).ToListAsync());

    private Task<List<CustomerBalanceEntry>> ReadCreditsAsync(Guid invoiceId)
        => ReadAsync(context => context.CustomerBalanceEntries.IgnoreQueryFilters().AsNoTracking().Where(entry => entry.BillingInvoiceId == invoiceId).ToListAsync());

    private Task<List<EmailOutboxMessage>> ReadEmailsAsync(Guid invoiceId)
        => ReadAsync(context => context.EmailOutboxMessages.AsNoTracking().Where(email => email.AttachedInvoiceId == invoiceId).ToListAsync());

    private Task<BillingWebhookEvent> ReadEventAsync(string eventId)
        => ReadAsync(context => context.BillingWebhookEvents.AsNoTracking().SingleAsync(item => item.ExternalEventId == eventId));

    private Task UpdateInvoiceAsync(Guid id, InvoiceStatus status)
        => ReadAsync(context => context.BillingInvoices.IgnoreQueryFilters().Where(invoice => invoice.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(invoice => invoice.Status, status)));

    private Task SetCompanyEmailAsync(string email)
        => ReadAsync(async context =>
        {
            var company = await context.CompanyProfiles.OrderBy(item => item.Id).FirstOrDefaultAsync();
            if (company == null)
                context.CompanyProfiles.Add(company = new CompanyProfile { Id = Guid.NewGuid(), Name = "Our company" });
            company.Email = email;
            return await context.SaveChangesAsync();
        });

    private Task ExecuteAsync(string sql) => ReadAsync(context => context.Database.ExecuteSqlRawAsync(sql));

    private async Task<T> ReadAsync<T>(Func<AppDbContext, Task<T>> read)
    {
        using var scope = _factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    #endregion
}
