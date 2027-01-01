using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.DTO;

public sealed class EverinnOrganizationListDto
{
    public List<EverinnOrganizationItemDto> Items { get; set; } = [];
    public int TotalItems { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
}

public sealed class EverinnOrganizationItemDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? OwnerName { get; set; }
    public string? OwnerEmail { get; set; }
    /// <summary>The billing organization it is linked to, if any.</summary>
    public Guid? LinkedOrganizationId { get; set; }
    public string? LinkedOrganizationName { get; set; }
}

public sealed class EverinnOrganizationsRequest
{
    public string? Search { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

/// <summary>An Everinn organization's usage against this organization's plan, and whether it can be linked.</summary>
public sealed class EverinnUsageDto
{
    /// <summary>The subscription that would be sent to Everinn; empty when there is none.</summary>
    public SubscriptionStatus? Status { get; set; }
    public bool CanLink { get; set; }
    /// <summary>Why it can't be linked. Empty when it can.</summary>
    public List<string> Problems { get; set; } = [];
    public List<EverinnFeatureUsageDto> Features { get; set; } = [];
}

/// <summary>One feature Everinn counts. Included and Max are empty for an unlimited feature or one the plan leaves out.</summary>
public sealed class EverinnFeatureUsageDto
{
    public Guid ApplicationFeatureId { get; set; }
    public string ModuleName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Used { get; set; }
    public int? Included { get; set; }
    /// <summary>Included plus every extra the plan sells.</summary>
    public int? Max { get; set; }
    /// <summary>Included plus the extras paid for: what the usage must fit in.</summary>
    public int? Limit { get; set; }
    /// <summary>Extras still to buy for the usage to fit; 0 when it fits or when no amount of extras is enough.</summary>
    public int ExtraNeeded { get; set; }
    public bool IsUnlimited { get; set; }
    public bool InPlan { get; set; }
    public bool Fits { get; set; }
}

public sealed class EverinnLinkRequest
{
    public string EverinnOrganizationId { get; set; } = string.Empty;
}

public sealed class EverinnSyncResultDto
{
    public bool Synced { get; set; }
    public DateTime? SyncedAt { get; set; }
}
