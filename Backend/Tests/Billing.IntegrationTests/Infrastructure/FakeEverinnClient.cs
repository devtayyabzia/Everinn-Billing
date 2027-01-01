using Billing.Application.Abstractions;

namespace Billing.IntegrationTests.Infrastructure;

/// <summary>Test double for IEverinnClient. Organizations not set up by a test are not answered.</summary>
public sealed class FakeEverinnClient : IEverinnClient
{
    public Dictionary<string, IReadOnlyDictionary<string, int>> Usage { get; } = [];
    public List<EverinnOrganization> Organizations { get; } = [];
    /// <summary>Everinn organizations whose sync fails, as if Everinn did not answer.</summary>
    public HashSet<string> SyncFails { get; } = [];
    public List<string> Synced { get; } = [];

    public Task<IReadOnlyDictionary<string, int>> GetUsageAsync(string everinnOrganizationId, CancellationToken cancellationToken = default)
        => Usage.TryGetValue(everinnOrganizationId, out var usage)
            ? Task.FromResult(usage)
            : throw new HttpRequestException("Everinn is unavailable.");

    public Task<EverinnOrganizationPage> GetOrganizationsAsync(string? search, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var found = Organizations
            .Where(organization => string.IsNullOrWhiteSpace(search)
                || organization.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || organization.Slug.Contains(search, StringComparison.OrdinalIgnoreCase)
                || organization.OwnerEmail?.Contains(search, StringComparison.OrdinalIgnoreCase) == true)
            .OrderBy(organization => organization.Name)
            .ToList();
        var page = found.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new EverinnOrganizationPage(page, found.Count, pageNumber, pageSize));
    }

    public Task SyncAsync(string everinnOrganizationId, CancellationToken cancellationToken = default)
    {
        if (SyncFails.Contains(everinnOrganizationId))
            throw new HttpRequestException("Everinn is unavailable.");
        Synced.Add(everinnOrganizationId);
        return Task.CompletedTask;
    }

    /// <summary>Owner emails Everinn holds as admin accounts.</summary>
    public HashSet<string> AdminEmails { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> TakenSlugs { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Owner emails whose check fails, as if Everinn did not answer.</summary>
    public HashSet<string> UnreachableEmails { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Billing organizations whose create fails, as if Everinn did not answer.</summary>
    public HashSet<Guid> Unreachable { get; } = [];
    /// <summary>Every organization Everinn created, with the id it gave.</summary>
    public List<(EverinnNewOrganization Request, string Id)> Created { get; } = [];

    /// <summary>Billing organizations Everinn already has an organization for, with its id.</summary>
    public Dictionary<Guid, string> Existing { get; } = [];

    public Task<EverinnOrganizationCheck> CheckOrganizationAsync(string slug, string ownerEmail, CancellationToken cancellationToken = default)
    {
        if (UnreachableEmails.Contains(ownerEmail))
            throw new HttpRequestException("Everinn is unavailable.");
        return Task.FromResult(new EverinnOrganizationCheck(!TakenSlugs.Contains(slug), false, AdminEmails.Contains(ownerEmail)));
    }

    public Task<EverinnCreatedOrganization> CreateOrganizationAsync(EverinnNewOrganization organization, CancellationToken cancellationToken = default)
    {
        if (Unreachable.Contains(organization.BillingOrganizationId))
            throw new HttpRequestException("Everinn is unavailable.");
        if (Existing.TryGetValue(organization.BillingOrganizationId, out var existingId))
            return Task.FromResult(new EverinnCreatedOrganization(existingId, false, false));
        lock (Created)
        {
            var existing = Created.FirstOrDefault(item => item.Request.BillingOrganizationId == organization.BillingOrganizationId);
            if (existing.Id != null)
                return Task.FromResult(new EverinnCreatedOrganization(existing.Id, false, false));

            var id = Guid.NewGuid().ToString();
            Created.Add((organization, id));
            TakenSlugs.Add(organization.Slug);
            return Task.FromResult(new EverinnCreatedOrganization(id, false, true));
        }
    }
}
