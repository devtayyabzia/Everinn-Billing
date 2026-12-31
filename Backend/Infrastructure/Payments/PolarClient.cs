using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Billing.Application.Abstractions;
using Billing.Application.Config;
using Billing.Application.Exceptions;
using Microsoft.Extensions.Options;

namespace Billing.Infrastructure.Payments;

public sealed class PolarClient : IPolarClient
{
    private readonly HttpClient _http;
    private readonly PolarConfig _config;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public PolarClient(IOptions<PolarConfig> config) : this(config, new HttpClientHandler())
    {
    }

    public PolarClient(IOptions<PolarConfig> config, HttpMessageHandler handler)
    {
        _config = config.Value;
        _http = new HttpClient(handler) { BaseAddress = new Uri(_config.BaseUrl) };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _config.AccessToken);
        _http.DefaultRequestHeaders.Add("Polar-Version", "2026-10");
    }

    public async Task<PolarCustomer> GetOrCreateCustomerAsync(Guid organizationId, string organizationName, string ownerEmail, CancellationToken ct = default)
    {
        var externalId = organizationId.ToString();

        var getResponse = await _http.GetAsync($"customers/external/{externalId}", ct);
        if (getResponse.IsSuccessStatusCode)
        {
            var existing = await Deserialize<PolarCustomerResponse>(getResponse, ct);
            return new PolarCustomer(existing.Id);
        }

        var body = new
        {
            email = ownerEmail,
            name = organizationName,
            external_id = externalId
        };
        var createResponse = await PostAsync("customers/", body, ct);
        createResponse.EnsureSuccessStatusCode();
        var created = await Deserialize<PolarCustomerResponse>(createResponse, ct);
        return new PolarCustomer(created.Id);
    }

    public async Task<PolarCheckoutSession> CreateCheckoutAsync(string customerId, decimal amount, string currency, Guid invoiceId, string invoiceNumber, string successUrl, CancellationToken ct = default)
    {
        // Polar amounts are in the smallest currency unit (e.g. 1000.00 USD → 100000).
        var amountInt = (long)Math.Round(amount * 100);

        var body = new
        {
            products = new[] { _config.ProductId },
            customer_id = customerId,
            success_url = successUrl,
            metadata = new Dictionary<string, string> { ["invoice_id"] = invoiceId.ToString(), ["invoice_number"] = invoiceNumber },
            prices = new Dictionary<string, object[]>
            {
                [_config.ProductId] = new object[]
                {
                    new
                    {
                        amount_type = "fixed",
                        price_amount = amountInt,
                        price_currency = currency.ToLower()
                    }
                }
            }
        };

        var response = await PostAsync("checkouts/", body, ct);
        response.EnsureSuccessStatusCode();
        var session = await Deserialize<PolarCheckoutResponse>(response, ct);
        return new PolarCheckoutSession(session.Id, session.Url);
    }

    public async Task<PolarChargeResult> ChargeOffSessionAsync(string customerId, decimal amount, string currency, Guid invoiceId, string invoiceNumber, CancellationToken ct = default)
    {
        var amountInt = (long)Math.Round(amount * 100);
        var orderBody = new
        {
            customer_id = customerId,
            product_id = _config.ProductId,
            currency = currency.ToLowerInvariant(),
            amount = amountInt,
            description = $"Invoice {invoiceNumber}",
            metadata = new Dictionary<string, string> { ["invoice_id"] = invoiceId.ToString(), ["invoice_number"] = invoiceNumber }
        };

        var created = await PostAsync("orders/", orderBody, ct);
        if (!created.IsSuccessStatusCode)
            throw new UserVisibleException(await ErrorMessageAsync(created, ct));

        var order = await Deserialize<PolarOrderResponse>(created, ct);
        int statusCode;
        string body;
        try
        {
            // From here the card can be charged, so a caller that stops waiting must not cut the answer off.
            var finalized = await PostAsync($"orders/{order.Id}/finalize", new { }, CancellationToken.None);
            body = await finalized.Content.ReadAsStringAsync(CancellationToken.None);
            statusCode = (int)finalized.StatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            return await ReadUnknownChargeAsync(order.Id);
        }

        if (statusCode == 200 && ReadString(body, "status") == "paid")
            return new PolarChargeResult(true, false, false, null);

        // Neither paid nor refused: still being taken, already being finalized, or Polar failed on the way.
        if (statusCode is 200 or 409 or >= 500)
            return await ReadUnknownChargeAsync(order.Id);

        var code = ErrorCode(body);
        if (statusCode == 402 && code.Contains("PaymentActionRequired", StringComparison.OrdinalIgnoreCase))
            return new PolarChargeResult(false, true, false, PortalPayUrl(order.Id));

        if (statusCode == 402)
            return new PolarChargeResult(false, false, false, null);

        if (statusCode == 403 && code.Contains("OffSessionChargesNotEnabled", StringComparison.OrdinalIgnoreCase))
            return new PolarChargeResult(false, false, true, null);

        throw new UserVisibleException(ReadFailure(body).Message);
    }

    // Only "paid" is a sure answer here: an order still a draft may be paid a moment later.
    private async Task<PolarChargeResult> ReadUnknownChargeAsync(string orderId)
    {
        var paid = false;
        try
        {
            var response = await _http.GetAsync($"orders/{orderId}", CancellationToken.None);
            paid = response.IsSuccessStatusCode
                && ReadString(await response.Content.ReadAsStringAsync(CancellationToken.None), "status") == "paid";
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            // Still unknown.
        }
        return new PolarChargeResult(paid, false, false, null, OutcomeUnknown: !paid);
    }

    public async Task<List<PolarOrder>> GetInvoiceOrdersAsync(Guid invoiceId, CancellationToken ct = default)
    {
        var response = await _http.GetAsync($"orders/?metadata[invoice_id]={invoiceId}&limit=100", ct);
        if (!response.IsSuccessStatusCode)
            throw new UserVisibleException(await ErrorMessageAsync(response, ct));
        var orders = await Deserialize<PolarOrdersResponse>(response, ct);
        return orders.Items
            .Select(order => new PolarOrder(order.Id, order.Status, order.TotalAmount / 100m, order.Currency, order.CustomerId, order.CreatedAt.UtcDateTime))
            .ToList();
    }

    public async Task<bool> HasSavedPaymentMethodAsync(string customerId, CancellationToken ct = default)
    {
        var response = await _http.GetAsync($"customers/{customerId}/payment-methods", ct);
        if (!response.IsSuccessStatusCode)
            throw new UserVisibleException(await ErrorMessageAsync(response, ct));

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return document.RootElement.TryGetProperty("items", out var items)
            && items.ValueKind == JsonValueKind.Array
            && items.GetArrayLength() > 0;
    }

    private string PortalPayUrl(string orderId)
    {
        if (string.IsNullOrWhiteSpace(_config.OrgSlug))
            throw new UserVisibleException("Payment:Polar:OrgSlug is required to confirm a card payment.");

        var host = _config.BaseUrl.Contains("sandbox", StringComparison.OrdinalIgnoreCase)
            ? "https://sandbox.polar.sh"
            : "https://polar.sh";
        return $"{host}/{Uri.EscapeDataString(_config.OrgSlug)}/portal/orders/{orderId}/pay";
    }

    public bool VerifyWebhookSignature(string webhookId, string webhookTimestamp, string webhookSignature, string rawBody)
    {
        if (string.IsNullOrEmpty(_config.WebhookSecret))
            return false;

        // Standard Webhooks: sign "webhook-id.webhook-timestamp.body" with HMAC-SHA256, base64-encoded secret.
        var secretBytes = Convert.FromBase64String(_config.WebhookSecret.Replace("whsec_", ""));
        var toSign = $"{webhookId}.{webhookTimestamp}.{rawBody}";
        var computed = Convert.ToBase64String(new HMACSHA256(secretBytes).ComputeHash(Encoding.UTF8.GetBytes(toSign)));

        // The signature header may contain multiple "v1,<sig>" entries separated by spaces.
        return webhookSignature
            .Split(' ')
            .Select(entry => entry.Replace("v1,", ""))
            .Any(sig => CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(sig),
                Encoding.UTF8.GetBytes(computed)));
    }

    private Task<HttpResponseMessage> PostAsync(string path, object body, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(body, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        return _http.PostAsync(path, content, ct);
    }

    private static async Task<T> Deserialize<T>(HttpResponseMessage response, CancellationToken ct)
    {
        var stream = await response.Content.ReadAsStreamAsync(ct);
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)!;
    }

    private static async Task<string> ErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
        => ReadFailure(await response.Content.ReadAsStringAsync(ct)).Message;

    private static (string Message, bool RequiresAction, string? Url) ReadFailure(string body)
    {
        const string fallback = "Polar could not charge the saved card.";
        if (string.IsNullOrWhiteSpace(body))
            return (fallback, false, null);

        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            var message = ReadString(root, "detail");
            if (string.IsNullOrWhiteSpace(message))
                message = ErrorCode(root);
            return (string.IsNullOrWhiteSpace(message) ? fallback : message, false, null);
        }
        catch (JsonException)
        {
            return (body, body.Contains("PaymentActionRequired", StringComparison.OrdinalIgnoreCase), null);
        }
    }

    private static string ErrorCode(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return ErrorCode(document.RootElement);
        }
        catch (JsonException)
        {
            return body;
        }
    }

    private static string ErrorCode(JsonElement root)
    {
        foreach (var name in new[] { "error", "code", "type" })
        {
            var value = ReadString(root, name);
            if (string.IsNullOrWhiteSpace(value))
                continue;
            var slash = value.LastIndexOf('/');
            return slash >= 0 ? value[(slash + 1)..] : value;
        }
        return "";
    }

    private static string? ReadString(string json, string name)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return ReadString(document.RootElement, name);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement root, string name)
        => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private sealed record PolarCustomerResponse([property: JsonPropertyName("id")] string Id);
    private sealed record PolarOrderResponse([property: JsonPropertyName("id")] string Id);
    private sealed record PolarOrdersResponse([property: JsonPropertyName("items")] List<PolarOrderItem> Items);
    private sealed record PolarOrderItem(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("total_amount")] long TotalAmount,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("customer_id")] string? CustomerId,
        [property: JsonPropertyName("created_at")] DateTimeOffset CreatedAt);
    private sealed record PolarCheckoutResponse(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("url")] string Url);
}
