using Billing.Core.Domain.Entities;

namespace Billing.IntegrationTests.Plans;

/// <summary>Features of a Suites plan as the API takes them.</summary>
internal static class SuitesPlanFeatures
{
    /// <summary>The on/off features every Suites plan must have. Users is left to the test, which chooses the quantity.</summary>
    public static readonly Guid[] AlwaysOn =
    [
        ApplicationFeatures.SuitesCalendarId, ApplicationFeatures.SuitesNoticeBoardId,
        ApplicationFeatures.SuitesEmployeesId, ApplicationFeatures.SuitesDocumentsId, ApplicationFeatures.SuitesLeavesId
    ];

    public static object On(Guid featureId) => new { applicationFeatureId = featureId, isEnabled = true };

    public static object[] WithAlwaysOn(params object[] features) => [.. features, .. AlwaysOn.Select(On)];
}
