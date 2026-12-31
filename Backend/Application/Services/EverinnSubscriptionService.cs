using Billing.Application.Abstractions;
using Billing.Application.DTO;
using Billing.Application.Specifications;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Application.Services;

/// <summary>Answers Everinn when it asks for an organization's subscription and limits.</summary>
public class EverinnSubscriptionService
{
    private const string DefaultUnavailableMessage = "This feature is temporarily unavailable.";

    private readonly IOrganizationRepository _organizations;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IApplicationRepository _applications;
    private readonly TimeProvider _clock;

    public EverinnSubscriptionService(
        IOrganizationRepository organizations, ISubscriptionRepository subscriptions, IApplicationRepository applications, TimeProvider clock)
    {
        _organizations = organizations;
        _subscriptions = subscriptions;
        _applications = applications;
        _clock = clock;
    }

    /// <returns>Null when the Everinn organization is not linked to billing, or has never had a subscription.</returns>
    public async Task<EverinnSubscriptionDto?> GetSubscription(string everinnOrganizationId)
    {
        var organization = await _organizations.GetBySpec(new OrganizationSpecification
        {
            EverinnOrganizationId = everinnOrganizationId,
            IgnoreQueryFilters = true,
            IncludeDetails = true
        });
        if (organization == null)
            return null;

        var link = organization.Applications.Single(item => item.ApplicationId == Applications.EverinnId);
        return await BuildAsync(organization.Id, link.IsActive);
    }

    /// <summary>What Everinn is sent when the organization is created there, before it is linked.</summary>
    /// <returns>Null when the organization has never had a subscription.</returns>
    public Task<EverinnSubscriptionDto?> GetSubscriptionForNewLink(Guid organizationId)
        => BuildAsync(organizationId, linkIsActive: true);

    #region Private helpers

    private async Task<EverinnSubscriptionDto?> BuildAsync(Guid organizationId, bool linkIsActive)
    {
        // A cancelled subscription is never current, but Everinn still has to be told about it.
        var subscription = await ReadSubscription(organizationId, isCurrent: true) ?? await ReadSubscription(organizationId, isCurrent: null);
        if (subscription == null)
            return null;

        var everinn = (await _applications.GetListBySpec(new ApplicationSpecification { Ids = [Applications.EverinnId], IncludeFeatures = true })).Single();
        var planApplication = subscription.PlanApplications.SingleOrDefault(application => application.ApplicationId == Applications.EverinnId);
        var mayUseEverinn = planApplication != null && everinn.IsActive && linkIsActive;
        var now = _clock.GetUtcNow().UtcDateTime;

        return new EverinnSubscriptionDto
        {
            OrganizationId = organizationId,
            SubscriptionId = subscription.Id,
            PlanName = subscription.BillingPlanVersion.Plan.Name,
            Status = subscription.Status,
            PeriodStart = subscription.CurrentPeriodStart,
            PeriodEnd = subscription.CurrentPeriodEnd,
            Features = everinn.Features
                .OrderBy(feature => feature.SortOrder)
                .Select(feature => mayUseEverinn
                    ? ToFeature(feature, subscription, planApplication!, everinn.Features, now)
                    : new EverinnFeatureDto { Code = feature.Code })
                .ToList()
        };
    }

    private Task<TenantSubscription?> ReadSubscription(Guid organizationId, bool? isCurrent)
        => _subscriptions.GetBySpec(new SubscriptionSpecification
        {
            TenantIds = [organizationId],
            IsCurrent = isCurrent,
            NewestFirst = true,
            IgnoreQueryFilters = true,
            IncludePlanCopy = true
        });

    private static EverinnFeatureDto ToFeature(
        ApplicationFeature feature, TenantSubscription subscription, SubscriptionPlanApplication planApplication,
        IReadOnlyCollection<ApplicationFeature> allFeatures, DateTime now)
    {
        var isCounted = feature.Kind == FeatureKind.Quota;
        // An unrestricted plan has everything on and unlimited whatever its copy says, even a feature disabled for everyone.
        if (subscription.BillingPlanVersion.Plan.IsUnrestricted)
            return new EverinnFeatureDto { Code = feature.Code, IsEnabled = true, IsUnlimited = isCounted };

        var planFeature = planApplication.Features.SingleOrDefault(item => item.ApplicationFeatureId == feature.Id);
        if (planFeature is not { IsEnabled: true })
            return new EverinnFeatureDto { Code = feature.Code };

        var parent = allFeatures.SingleOrDefault(item => item.Id == feature.ParentFeatureId);
        var disabled = feature.IsDisabledAt(now) ? feature : parent?.IsDisabledAt(now) == true ? parent : null;
        var extras = subscription.FeatureAdjustments
            .Where(extra => extra.ApplicationFeatureId == feature.Id && extra.Status == FeatureAdjustmentStatus.Active)
            .Sum(extra => extra.Quantity);

        return new EverinnFeatureDto
        {
            Code = feature.Code,
            IsEnabled = true,
            IsUnlimited = isCounted && planFeature.IsUnlimited,
            Limit = isCounted && !planFeature.IsUnlimited ? (planFeature.Quantity ?? 0) + extras : null,
            UnavailableMessage = disabled == null ? null : string.IsNullOrWhiteSpace(disabled.DisabledMessage) ? DefaultUnavailableMessage : disabled.DisabledMessage,
            UnavailableUntil = disabled?.DisabledUntil
        };
    }

    #endregion
}
