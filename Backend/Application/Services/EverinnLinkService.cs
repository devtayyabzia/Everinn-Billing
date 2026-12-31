using Billing.Application.Abstractions;
using Billing.Application.Common;
using Billing.Application.DTO;
using Billing.Application.Exceptions;
using Billing.Application.Specifications;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using Microsoft.Extensions.Logging;

namespace Billing.Application.Services;

/// <summary>
/// Links an organization to its organization in Everinn, then asks Everinn to read the subscription from billing.
/// Everinn also reads it in its daily sync, so a failed request here is caught up by then.
/// </summary>
public class EverinnLinkService
{
    public const int MaxPageSize = 50;
    public const string EverinnUnavailableMessage = "Everinn did not answer. Try again in a moment.";
    public const string SyncFailedMessage = "Everinn did not answer, so the plan and limits weren't sent. Try again in a moment.";

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IApplicationRepository _applications;
    private readonly IEverinnClient _everinn;
    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _clock;
    private readonly ILogger<EverinnLinkService> _logger;

    public EverinnLinkService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IApplicationRepository applications,
        IEverinnClient everinn, ICurrentUser currentUser, TimeProvider clock, ILogger<EverinnLinkService> logger)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _applications = applications;
        _everinn = everinn;
        _currentUser = currentUser;
        _clock = clock;
        _logger = logger;
    }

    public async Task<EverinnOrganizationListDto> GetEverinnOrganizations(
        Guid organizationId, EverinnOrganizationsRequest request, CancellationToken cancellationToken = default)
    {
        await ReadOrganizationAsync(organizationId);
        var pageNumber = Math.Max(request.PageNumber, 1);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        EverinnOrganizationPage page;
        try
        {
            page = await _everinn.GetOrganizationsAsync(request.Search, pageNumber, pageSize, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Listing the organizations in Everinn failed.");
            throw new UserVisibleException(EverinnUnavailableMessage);
        }

        var everinnIds = page.Items.Select(item => item.Id).ToList();
        var linked = await _organizations.GetListBySpec(new OrganizationSpecification
        {
            EverinnOrganizationIds = everinnIds,
            IgnoreQueryFilters = true,
            IncludeApplications = true
        });

        return new EverinnOrganizationListDto
        {
            TotalItems = page.TotalItems,
            PageNumber = page.PageNumber,
            PageSize = page.PageSize,
            Items = page.Items.Select(item =>
            {
                var owner = linked.FirstOrDefault(organization => EverinnLink(organization)?.ExternalOrganizationId == item.Id);
                return new EverinnOrganizationItemDto
                {
                    Id = item.Id,
                    Name = item.Name,
                    Slug = item.Slug,
                    IsActive = item.IsActive,
                    CreatedAt = item.CreatedAt,
                    OwnerName = item.OwnerName,
                    OwnerEmail = item.OwnerEmail,
                    LinkedOrganizationId = owner?.Id,
                    LinkedOrganizationName = owner?.Name
                };
            }).ToList()
        };
    }

    /// <param name="everinnOrganizationId">Empty for the Everinn organization this one is linked to.</param>
    public async Task<EverinnUsageDto> GetUsage(Guid organizationId, string? everinnOrganizationId, CancellationToken cancellationToken = default)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        everinnOrganizationId = string.IsNullOrWhiteSpace(everinnOrganizationId)
            ? EverinnLink(organization)?.ExternalOrganizationId ?? throw new UserVisibleException($"{organization.Name} is not linked to Everinn.")
            : everinnOrganizationId.Trim();

        var problems = await FindLinkProblemsAsync(organization, everinnOrganizationId);
        return await CheckUsageAsync(organization, everinnOrganizationId, problems, cancellationToken);
    }

    public async Task<EverinnSyncResultDto> Link(Guid organizationId, EverinnLinkRequest request, CancellationToken cancellationToken = default)
    {
        var everinnOrganizationId = request.EverinnOrganizationId?.Trim();
        if (string.IsNullOrEmpty(everinnOrganizationId))
            throw new UserVisibleException("Choose an organization in Everinn.");

        var organization = await ReadOrganizationAsync(organizationId);
        var problems = await FindLinkProblemsAsync(organization, everinnOrganizationId);
        if (problems.Count > 0)
            throw new UserVisibleException(problems[0]);
        var usage = await CheckUsageAsync(organization, everinnOrganizationId, problems, cancellationToken);
        if (!usage.CanLink)
            throw new UserVisibleException(usage.Problems[0]);

        var link = new OrganizationApplication
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            ApplicationId = Applications.EverinnId,
            ExternalOrganizationId = everinnOrganizationId,
            ProvisionedAt = _clock.GetUtcNow().UtcDateTime,
            LinkedBy = _currentUser.UserId
        };
        await _organizations.Add(link);
        return await SyncLinkAsync(link, cancellationToken);
    }

    public async Task<EverinnSyncResultDto> Sync(Guid organizationId, CancellationToken cancellationToken = default)
    {
        var organization = await ReadOrganizationAsync(organizationId);
        var link = EverinnLink(organization) ?? throw new UserVisibleException($"{organization.Name} is not linked to Everinn.");
        link.Organization = null!;

        var result = await SyncLinkAsync(link, cancellationToken);
        if (!result.Synced)
            throw new UserVisibleException(SyncFailedMessage);
        return result;
    }

    #region Private helpers

    private async Task<Organization> ReadOrganizationAsync(Guid organizationId)
        => await _organizations.GetBySpec(new OrganizationSpecification { Id = organizationId, IgnoreQueryFilters = true, IncludeApplications = true })
            ?? throw new NotFoundException("Organization", organizationId);

    private static OrganizationApplication? EverinnLink(Organization organization)
        => organization.Applications.FirstOrDefault(link => link.ApplicationId == Applications.EverinnId);

    // Problems that need no answer from Everinn: who is linked to what.
    private async Task<List<string>> FindLinkProblemsAsync(Organization organization, string everinnOrganizationId)
    {
        var problems = new List<string>();
        if (EverinnLink(organization) != null)
            problems.Add($"{organization.Name} is already linked to Everinn.");

        var other = await _organizations.GetBySpec(new OrganizationSpecification { EverinnOrganizationId = everinnOrganizationId, IgnoreQueryFilters = true });
        if (other != null && other.Id != organization.Id)
            problems.Add($"This organization in Everinn is already linked to {other.Name}.");
        return problems;
    }

    private async Task<EverinnUsageDto> CheckUsageAsync(
        Organization organization, string everinnOrganizationId, List<string> problems, CancellationToken cancellationToken)
    {
        var subscription = await ReadSubscriptionAsync(organization.Id, isCurrent: true) ?? await ReadSubscriptionAsync(organization.Id, isCurrent: null);
        var planApplication = subscription?.PlanApplications.FirstOrDefault(item => item.ApplicationId == Applications.EverinnId);
        var isUnrestricted = subscription?.BillingPlanVersion.Plan.IsUnrestricted == true;
        if (subscription == null)
            problems.Add("There is no subscription to send to Everinn.");
        else if (!isUnrestricted && planApplication?.Features.Any(feature => feature.IsEnabled) != true)
            problems.Add("The plan doesn't include Everinn, so there is nothing to send to Everinn.");

        var usage = await ReadUsageAsync(everinnOrganizationId, cancellationToken);
        var everinn = (await _applications.GetListBySpec(new ApplicationSpecification { Ids = [Applications.EverinnId], IncludeFeatures = true })).Single();

        var features = new List<EverinnFeatureUsageDto>();
        foreach (var feature in everinn.Features.OrderBy(item => item.SortOrder))
        {
            if (!usage.TryGetValue(feature.Code, out var used))
                continue;
            var planFeature = planApplication?.Features.FirstOrDefault(item => item.ApplicationFeatureId == feature.Id && item.IsEnabled);
            var row = ToFeatureUsage(feature, used, planFeature, isUnrestricted);
            if (!row.Fits)
                problems.Add($"{row.Name}: {used} in use, but this plan allows at most {row.Max}.");
            features.Add(row);
        }

        return new EverinnUsageDto { Status = subscription?.Status, Problems = problems, CanLink = problems.Count == 0, Features = features };
    }

    private static EverinnFeatureUsageDto ToFeatureUsage(ApplicationFeature feature, int used, SubscriptionPlanFeature? planFeature, bool isUnrestricted)
    {
        var row = new EverinnFeatureUsageDto { ApplicationFeatureId = feature.Id, Name = feature.Name, Used = used, Fits = true };
        if (isUnrestricted)
        {
            row.InPlan = true;
            row.IsUnlimited = true;
            return row;
        }
        // A feature the plan leaves out is not checked, as when choosing a plan.
        if (planFeature == null)
            return row;

        row.InPlan = true;
        row.IsUnlimited = planFeature.IsUnlimited;
        if (planFeature.IsUnlimited)
            return row;

        row.Included = planFeature.Quantity ?? 0;
        row.Max = row.Included + planFeature.MaxAdditionalQuantity;
        var limit = new FeatureLimit(planFeature.Quantity, planFeature.IsUnlimited, planFeature.MaxAdditionalQuantity, planFeature.AdditionalQuantityStep);
        row.Fits = BillingPricing.ExtraUnitsFor(limit, used).Fits;
        return row;
    }

    private Task<TenantSubscription?> ReadSubscriptionAsync(Guid organizationId, bool? isCurrent)
        => _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [organizationId],
            IsCurrent = isCurrent,
            NewestFirst = true,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true
        });

    private async Task<IReadOnlyDictionary<string, int>> ReadUsageAsync(string everinnOrganizationId, CancellationToken cancellationToken)
    {
        try
        {
            return await _everinn.GetUsageAsync(everinnOrganizationId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Reading the usage of Everinn organization {EverinnOrganizationId} failed.", everinnOrganizationId);
            throw new UserVisibleException(ChoosePlanService.UsageUnavailableMessage);
        }
    }

    private async Task<EverinnSyncResultDto> SyncLinkAsync(OrganizationApplication link, CancellationToken cancellationToken)
    {
        var synced = true;
        try
        {
            await _everinn.SyncAsync(link.ExternalOrganizationId, cancellationToken);
            link.SyncedAt = _clock.GetUtcNow().UtcDateTime;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Asking Everinn to sync organization {EverinnOrganizationId} failed.", link.ExternalOrganizationId);
            link.SyncFailedAt = _clock.GetUtcNow().UtcDateTime;
            synced = false;
        }
        await _organizations.Update(link);
        return new EverinnSyncResultDto { Synced = synced, SyncedAt = link.SyncedAt };
    }

    #endregion
}
