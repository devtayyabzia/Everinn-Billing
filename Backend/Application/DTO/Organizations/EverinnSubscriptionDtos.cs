using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

/// <summary>What Everinn needs to know about one organization. Everinn reads the same shape (BillingSubscriptionDto); a change here must be made there too.</summary>
public sealed class EverinnSubscriptionDto
{
    public Guid OrganizationId { get; set; }
    public Guid SubscriptionId { get; set; }
    public string PlanName { get; set; } = string.Empty;
    public SubscriptionStatus Status { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public List<EverinnFeatureDto> Features { get; set; } = [];
}

public sealed class EverinnFeatureDto
{
    public string Code { get; set; } = string.Empty;
    /// <summary>The plan includes it. Stays true while <see cref="UnavailableMessage"/> is set.</summary>
    public bool IsEnabled { get; set; }
    public bool IsUnlimited { get; set; }
    /// <summary>Counted features only: the included quantity plus the active extras.</summary>
    public int? Limit { get; set; }
    /// <summary>Set while an admin has disabled the feature for every organization.</summary>
    public string? UnavailableMessage { get; set; }
    public DateTime? UnavailableUntil { get; set; }
}
