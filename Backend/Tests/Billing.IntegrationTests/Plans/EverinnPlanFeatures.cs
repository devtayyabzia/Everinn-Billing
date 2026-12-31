using Billing.Core.Domain.Entities;

namespace Billing.IntegrationTests.Plans;

/// <summary>Features of an Everinn plan as the API takes them.</summary>
internal static class EverinnPlanFeatures
{
    /// <summary>The on/off features every Everinn plan must have. Employees is left to the test, which chooses the quantity.</summary>
    public static readonly Guid[] AlwaysOn =
    [
        ApplicationFeatures.EverinnCalendarId, ApplicationFeatures.EverinnNoticeBoardId,
        ApplicationFeatures.EverinnClientManagementId, ApplicationFeatures.EverinnTimeLinksIntegrationId,
        ApplicationFeatures.EverinnDocumentsId, ApplicationFeatures.EverinnLeavesId
    ];

    public static object On(Guid featureId) => new { applicationFeatureId = featureId, isEnabled = true };

    public static object[] WithAlwaysOn(params object[] features) => [.. features, .. AlwaysOn.Select(On)];
}
