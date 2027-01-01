using Billing.Application.DTO;

namespace Billing.Application.Abstractions;

public interface IEverinnClient
{
    /// <summary>How much of each counted feature the organization uses now, by feature code. Throws when Everinn does not answer.</summary>
    /// <param name="everinnOrganizationId">The organization's id in Everinn.</param>
    Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string everinnOrganizationId, CancellationToken cancellationToken = default);

    /// <summary>Everinn's organizations, by name. Throws when Everinn does not answer.</summary>
    /// <param name="search">Part of the name, slug or owner's email.</param>
    Task<EverinnOrganizationPage> GetOrganizationsAsync(string? search, int pageNumber, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Asks Everinn to read the organization's subscription from billing now. Throws when Everinn does not answer or refuses.</summary>
    Task SyncAsync(string everinnOrganizationId, CancellationToken cancellationToken = default);

    /// <summary>Whether the slug is free in Everinn and what Everinn knows about the owner's email. Throws when Everinn does not answer.</summary>
    Task<EverinnOrganizationCheck> CheckOrganizationAsync(string slug, string ownerEmail, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the organization in Everinn with its subscription, and Everinn emails the owner an invitation. When billing's
    /// organization is already in Everinn, answers with that one instead. Throws when Everinn does not answer or refuses.
    /// </summary>
    Task<EverinnCreatedOrganization> CreateOrganizationAsync(EverinnNewOrganization organization, CancellationToken cancellationToken = default);
}

public sealed record EverinnOrganizationCheck(bool SlugAvailable, bool OwnerHasAccount, bool OwnerIsAdminAccount);

/// <summary>Everinn reads this shape (BillingCreateOrganizationRequest); a change there must be made here too.</summary>
public sealed record EverinnNewOrganization(
    Guid BillingOrganizationId, string Name, string Slug, string CountryCode, string? Currency, EverinnNewOwner Owner, EverinnSubscriptionDto Subscription);

public sealed record EverinnNewOwner(string FirstName, string LastName, string Email);

public sealed record EverinnCreatedOrganization(string OrganizationId, bool OwnerHasAccount, bool Created);

/// <summary>Everinn sends this shape (BillingOrganizationDto); a change there must be made here too.</summary>
public sealed record EverinnOrganization(
    string Id, string Name, string Slug, bool IsActive, DateTime CreatedAt, string? OwnerName, string? OwnerEmail);

public sealed record EverinnOrganizationPage(IReadOnlyList<EverinnOrganization> Items, int TotalItems, int PageNumber, int PageSize);
