namespace Billing.Application.Helpers;

public static class EverinnIds
{
    /// <summary>The one form an Everinn organization id is saved and compared in; null when it is not a valid id.</summary>
    public static string? Normalize(string? value)
        => Guid.TryParse(value?.Trim(), out var id) && id != Guid.Empty ? id.ToString("D") : null;
}
