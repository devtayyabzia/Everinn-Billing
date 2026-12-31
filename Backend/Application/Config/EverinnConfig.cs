namespace Billing.Application.Config;

/// <summary>How to reach Everinn. Bound from the "Products:Suites" section.</summary>
public sealed class EverinnConfig
{
    public string BaseUrl { get; set; } = string.Empty;
    /// <summary>The same value as "Billing:SigningSecret" in Everinn.</summary>
    public string SigningSecret { get; set; } = string.Empty;

    public bool IsValid => !string.IsNullOrWhiteSpace(SigningSecret)
        && Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
