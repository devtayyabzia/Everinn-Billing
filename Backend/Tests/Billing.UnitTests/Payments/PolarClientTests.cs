using System.Net;
using System.Text;
using Billing.Application.Config;
using Billing.Infrastructure.Payments;
using Microsoft.Extensions.Options;

namespace Billing.UnitTests.Payments;

// Charging a saved card makes a draft order, which charges nothing, and then finalizes it, which charges the card.
public class PolarClientTests
{
    [Theory]
    [InlineData("no answer", "paid", true, false)]
    [InlineData("no answer", "draft", false, true)]
    [InlineData("no answer", "no answer", false, true)]
    [InlineData("error 500", "paid", true, false)]
    [InlineData("error 500", "pending", false, true)]
    [InlineData("still pending", "pending", false, true)]
    public async Task AChargeWithoutAClearAnswer_IsLookedUp_AndUnknownUnlessPaid(string finalize, string orderStatus, bool succeeded, bool unknown)
    {
        var polar = new FakePolar(request => request switch
        {
            "POST orders/" => Json("""{"id":"order_1","status":"draft"}"""),
            "POST orders/order_1/finalize" when finalize == "no answer" => throw new TaskCanceledException("Polar took too long."),
            "POST orders/order_1/finalize" when finalize == "error 500" => Json("{}", HttpStatusCode.InternalServerError),
            "POST orders/order_1/finalize" => Json("""{"id":"order_1","status":"pending"}"""),
            "GET orders/order_1" when orderStatus == "no answer" => throw new HttpRequestException("Polar is unavailable."),
            "GET orders/order_1" => Json($$"""{"id":"order_1","status":"{{orderStatus}}"}"""),
            _ => throw new InvalidOperationException(request)
        });

        var result = await ChargeAsync(polar);

        Assert.Equal((succeeded, unknown), (result.Succeeded, result.OutcomeUnknown));
        Assert.Equal(1, polar.Requests.Count(request => request.EndsWith("/finalize")));
    }

    [Fact]
    public async Task APaidCharge_Succeeds_AndADecline_IsNotUnknown()
    {
        var paid = await ChargeAsync(Finalizing(Json("""{"id":"order_1","status":"paid"}""")));
        var declined = await ChargeAsync(Finalizing(Json("""{"error":"PaymentFailed"}""", HttpStatusCode.PaymentRequired)));

        Assert.True(paid.Succeeded);
        Assert.Equal((false, false), (declined.Succeeded, declined.OutcomeUnknown));
    }

    [Fact]
    public async Task ADraftOrderThatCouldNotBeMade_Throws_BecauseNothingWasCharged()
    {
        var polar = new FakePolar(_ => throw new TaskCanceledException("Polar took too long."));

        await Assert.ThrowsAnyAsync<Exception>(() => ChargeAsync(polar));

        Assert.Equal(["POST orders/"], polar.Requests);
    }

    [Fact]
    public async Task TheOrdersOfAnInvoice_AreFoundByTheInvoiceIdSavedOnThem()
    {
        var invoiceId = Guid.NewGuid();
        var polar = new FakePolar(_ => Json("""
            {"items":[{"id":"order_1","status":"paid","total_amount":123456,"currency":"usd","customer_id":"customer_1","created_at":"2026-12-30T10:00:00Z"}],
             "pagination":{"total_count":1,"max_page":1}}
            """));

        var order = Assert.Single(await Client(polar).GetInvoiceOrdersAsync(invoiceId));

        Assert.Equal([$"GET orders/?metadata[invoice_id]={invoiceId}&limit=100"], polar.Requests);
        Assert.True(order.IsPaid);
        Assert.Equal(("order_1", 1234.56m, "usd", "customer_1"), (order.Id, order.TotalAmount, order.Currency, order.CustomerId));
        Assert.Equal(new DateTime(2026, 12, 30, 10, 0, 0, DateTimeKind.Utc), order.CreatedAt);
    }

    private static FakePolar Finalizing(HttpResponseMessage answer)
        => new(request => request == "POST orders/" ? Json("""{"id":"order_1","status":"draft"}""") : answer);

    private static Task<Application.Abstractions.PolarChargeResult> ChargeAsync(FakePolar polar)
        => Client(polar).ChargeOffSessionAsync("customer_1", 1000m, "USD", Guid.NewGuid(), "INV-1");

    private static PolarClient Client(FakePolar polar)
        => new(Options.Create(new PolarConfig { BaseUrl = "https://polar.test/v1/", AccessToken = "token", ProductId = "product_1", OrgSlug = "us" }), polar);

    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK)
        => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class FakePolar(Func<string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = Uri.UnescapeDataString(request.RequestUri!.PathAndQuery).Replace("/v1/", "");
            Requests.Add($"{request.Method} {path}");
            return Task.FromResult(answer(Requests[^1]));
        }
    }
}
