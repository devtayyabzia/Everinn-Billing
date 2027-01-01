using Billing.Application.DTO;
using Billing.Application.Helpers;
using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;
using ProductApplication = Billing.Core.Domain.Entities.Application;

namespace Billing.UnitTests.Helpers;

// The subscription includes 10 users and sells up to 5 more in one pack. It includes 3 projects and sells no more.
public class EverinnFitTests
{
    private static readonly ProductApplication Everinn = new()
    {
        Id = Applications.EverinnId,
        Name = "Everinn",
        Features =
        [
            new ApplicationFeature { Id = ApplicationFeatures.EverinnUsersId, ModuleId = ApplicationModules.EverinnEmployeeManagementId, Code = "users", Name = "Users", SortOrder = 1 },
            new ApplicationFeature { Id = ApplicationFeatures.EverinnProjectsId, ModuleId = ApplicationModules.EverinnWorkManagementId, Code = "projects", Name = "Projects", SortOrder = 2 }
        ]
    };

    [Theory]
    [InlineData(10, 0, true, 0, null)]
    [InlineData(15, 5, true, 0, null)]
    [InlineData(12, 0, false, 5, "Users: 12 in use, but this organization has 10. Buy at least 5 extra first.")]
    [InlineData(16, 5, false, 0, "Users: 16 in use, but this plan allows at most 15.")]
    public void UsageIsComparedWithWhatIsPaidFor(int used, int paidExtras, bool fits, int extraNeeded, string? problem)
    {
        var row = Users(used, Subscription(paidExtras, FeatureAdjustmentStatus.Active));

        Assert.Equal((10, 15, 10 + paidExtras, fits, extraNeeded), (row.Included, row.Max, row.Limit, row.Fits, row.ExtraNeeded));
        Assert.Equal(problem, EverinnFit.Problem(row));
    }

    [Theory]
    [InlineData(FeatureAdjustmentStatus.PendingPayment)]
    [InlineData(FeatureAdjustmentStatus.Cancelled)]
    [InlineData(FeatureAdjustmentStatus.Ended)]
    public void ExtrasThatAreNotPaidAndRunning_DoNotCount(FeatureAdjustmentStatus status)
        => Assert.False(Users(12, Subscription(5, status)).Fits);

    [Fact]
    public void Rows_NameTheirModule_InModuleOrder()
    {
        var rows = EverinnFit.Compare(Everinn, Subscription(0, FeatureAdjustmentStatus.Active), new Dictionary<string, int> { ["projects"] = 1, ["users"] = 1 });

        Assert.Equal(["Employee Management", "Work Management"], rows.Select(row => row.ModuleName));
    }

    [Fact]
    public void AnUnrestrictedPlan_AlwaysFits()
    {
        var subscription = Subscription(0, FeatureAdjustmentStatus.Active);
        subscription.BillingPlanVersion.Plan.IsUnrestricted = true;

        var row = Users(500, subscription);

        Assert.True(row.Fits);
        Assert.True(row.IsUnlimited);
    }

    [Fact]
    public void AFeatureThePlanLeavesOut_IsNotChecked()
    {
        var subscription = Subscription(0, FeatureAdjustmentStatus.Active);
        subscription.PlanApplications.Single().Features.Single(item => item.ApplicationFeatureId == ApplicationFeatures.EverinnUsersId).IsEnabled = false;

        var row = Users(500, subscription);

        Assert.True(row.Fits);
        Assert.False(row.InPlan);
    }

    [Theory]
    [InlineData(0, false, 49)]
    [InlineData(49, true, 0)]
    public void InAPerSeatPlanWithoutACap_EverySeatAboveTheFirstMustBePaidFor(int paidSeats, bool fits, int extraNeeded)
    {
        var subscription = Subscription(paidSeats, FeatureAdjustmentStatus.Active);
        var seats = subscription.PlanApplications.Single().Features.Single(item => item.ApplicationFeatureId == ApplicationFeatures.EverinnUsersId);
        (seats.Quantity, seats.MaxAdditionalQuantity, seats.AdditionalQuantityStep) = (1, PlanPriceAmounts.NoSeatCap, 1);

        var row = Users(50, subscription);

        Assert.Equal((fits, extraNeeded, (int?)null), (row.Fits, row.ExtraNeeded, row.Max));
    }

    private static EverinnFeatureUsageDto Users(int used, TenantSubscription subscription)
        => EverinnFit.Compare(Everinn, subscription, new Dictionary<string, int> { ["users"] = used }).Single();

    private static TenantSubscription Subscription(int extraUsers, FeatureAdjustmentStatus status) => new()
    {
        BillingPlanVersion = new BillingPlanVersion { Plan = new BillingPlan() },
        PlanApplications =
        [
            new SubscriptionPlanApplication
            {
                ApplicationId = Applications.EverinnId,
                Features =
                [
                    new SubscriptionPlanFeature { ApplicationFeatureId = ApplicationFeatures.EverinnUsersId, IsEnabled = true, Quantity = 10, MaxAdditionalQuantity = 5, AdditionalQuantityStep = 5 },
                    new SubscriptionPlanFeature { ApplicationFeatureId = ApplicationFeatures.EverinnProjectsId, IsEnabled = true, Quantity = 3 }
                ]
            }
        ],
        FeatureAdjustments = extraUsers == 0
            ? []
            : [new TenantFeatureAdjustment { ApplicationFeatureId = ApplicationFeatures.EverinnUsersId, Quantity = extraUsers, Status = status }]
    };
}
