using Billing.Core.Domain.Entities;

namespace Billing.UnitTests.Billing;

public class FeatureParentTests
{
    [Fact]
    public void AParent_IsATopLevelFeatureOfTheSameApplication()
    {
        var features = ApplicationFeatures.FeatureSet().ToDictionary(feature => feature.Id);

        foreach (var child in features.Values.Where(feature => feature.ParentFeatureId != null))
        {
            var parent = features[child.ParentFeatureId!.Value];
            Assert.Equal(child.ApplicationId, parent.ApplicationId);
            Assert.Null(parent.ParentFeatureId);
            // A feature every plan must have can't depend on one a plan may leave out.
            Assert.True(!child.IsMandatory || parent.IsMandatory);
        }
    }

    [Fact]
    public void SomeFeatures_NeedAnother_AndClientManagementNeedsNone()
    {
        var features = ApplicationFeatures.FeatureSet().ToDictionary(feature => feature.Id);

        Assert.Equal(ApplicationFeatures.EverinnProjectsId, features[ApplicationFeatures.EverinnBoardsId].ParentFeatureId);
        Assert.Equal(ApplicationFeatures.EverinnAttendanceId, features[ApplicationFeatures.EverinnZkTecoIntegrationId].ParentFeatureId);
        Assert.Equal(ApplicationFeatures.EverinnCalendarId, features[ApplicationFeatures.EverinnGoogleCalendarIntegrationId].ParentFeatureId);
        Assert.Null(features[ApplicationFeatures.EverinnClientManagementId].ParentFeatureId);
    }
}
