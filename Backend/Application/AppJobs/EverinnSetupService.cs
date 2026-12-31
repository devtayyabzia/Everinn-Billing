using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.Exceptions;
using Billing.Application.Services;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;

namespace Billing.Application.AppJobs;

/// <summary>Creates a new organization in Everinn and links it. Safe to run again after a failure.</summary>
public class EverinnSetupService
{
    // Enough for any real clash; past it something is wrong and the setup fails instead of trying forever.
    private const int MaxSlugNumber = 50;

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly EverinnSubscriptionService _everinnSubscriptions;
    private readonly IEverinnClient _everinn;
    private readonly IAppJobQueue _jobs;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;
    private readonly ILogger<EverinnSetupService> _logger;

    public EverinnSetupService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, EverinnSubscriptionService everinnSubscriptions,
        IEverinnClient everinn, IAppJobQueue jobs, ICurrentUser currentUser, TimeProvider clock, ILogger<EverinnSetupService> logger)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _everinnSubscriptions = everinnSubscriptions;
        _everinn = everinn;
        _jobs = jobs;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
    }

    /// <summary>Does nothing when the organization is already linked or its plan has no Everinn. Throws when Everinn fails, so the job is tried again.</summary>
    public async Task SetUpAsync(Guid organizationId, Guid? startedByUserId, CancellationToken cancellationToken = default)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        if (EverinnLink(organization) != null || !await PlanIncludesEverinnAsync(organizationId))
            return;

        var subscription = await _everinnSubscriptions.GetSubscriptionForNewLink(organizationId)
            ?? throw new InvalidOperationException($"Organization {organizationId} has no subscription to send to Everinn.");
        var detail = organization.Detail ?? throw new InvalidOperationException($"Organization {organizationId} has no details.");
        var owner = detail.OwnerUser ?? throw new InvalidOperationException($"Organization {organizationId} has no owner.");

        var slug = await FreeSlugAsync(organization.Slug, owner.Email, cancellationToken);
        var created = await _everinn.CreateOrganizationAsync(new EverinnNewOrganization(
            organization.Id, organization.Name, slug, detail.CountryCode,
            new EverinnNewOwner(owner.FirstName, owner.LastName, owner.Email), subscription), cancellationToken);

        var other = await _organizations.GetBySpec(new OrganizationSpecification { EverinnOrganizationId = created.OrganizationId, IgnoreQueryFilters = true });
        if (other != null)
            throw new InvalidOperationException($"Everinn organization {created.OrganizationId} is already linked to billing organization {other.Id}.");

        var now = _clock.GetUtcNow().UtcDateTime;
        await _organizations.Add(new OrganizationApplication
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            ApplicationId = Applications.EverinnId,
            ExternalOrganizationId = created.OrganizationId,
            ProvisionedAt = now,
            LinkedBy = startedByUserId,
            // Everinn saved the subscription while it created the organization.
            SyncedAt = now
        });
        _logger.LogInformation("Organization {OrganizationId} was {Action} Everinn organization {EverinnOrganizationId}.",
            organization.Id, created.Created ? "created as" : "linked to the existing", created.OrganizationId);
    }

    public async Task QueueAgainAsync(Guid organizationId)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        if (EverinnLink(organization) != null)
            throw new UserVisibleException($"{organization.Name} is already linked to Everinn.");
        if (!await PlanIncludesEverinnAsync(organizationId))
            throw new UserVisibleException($"{organization.Name}'s plan does not include Everinn.");

        _jobs.QueueEverinnSetup(organizationId, _currentUser.UserId);
    }

    #region Private helpers

    private async Task<Organization> ReadOrganizationAsync(Guid organizationId)
        => await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeDetails = true })
            ?? throw new NotFoundException("Organization", organizationId);

    private static OrganizationApplication? EverinnLink(Organization organization)
        => organization.Applications.FirstOrDefault(link => link.ApplicationId == Applications.EverinnId);

    private async Task<bool> PlanIncludesEverinnAsync(Guid organizationId)
    {
        var subscription = await _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [organizationId],
            IsCurrent = true,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true
        });
        return subscription?.PlanApplications.Any(application => application.ApplicationId == Applications.EverinnId) == true;
    }

    // Everinn keeps its own slugs. Billing's slug is kept, and only Everinn gets "acme-2", "acme-3" when "acme" is taken there.
    private async Task<string> FreeSlugAsync(string slug, string ownerEmail, CancellationToken cancellationToken)
    {
        for (var number = 1; number <= MaxSlugNumber; number++)
        {
            var candidate = number == 1 ? slug : $"{slug}-{number}";
            var check = await _everinn.CheckOrganizationAsync(candidate, ownerEmail, cancellationToken);
            if (check.SlugAvailable)
                return candidate;
        }
        throw new InvalidOperationException($"No free slug for {slug} in Everinn up to {slug}-{MaxSlugNumber}.");
    }

    #endregion
}
