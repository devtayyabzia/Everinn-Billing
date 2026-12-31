using Billing.Core.Domain.Billing;
using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.UnitTests.Billing;

public class PlanPriceAmountsTests
{
    private static readonly Guid Core = Guid.NewGuid();
    private static readonly Guid Payroll = Guid.NewGuid();
    private static readonly Guid App = Guid.NewGuid();

    [Fact]
    public void ABundle_CostsTheSumOfItsModules_AndKeepsItsOwnExtraUserPrice()
    {
        var (version, price, users) = Plan(SeatBillingModel.SeatBundle, seats: 10, maxExtra: 5);
        price.FeatureExtras.Add(new BillingPlanPriceFeatureExtra { PlanFeature = users, BillingPlanFeatureId = users.Id, ExtraPackAmount = 10m });

        PlanPriceAmounts.Recalculate(version, price, ModuleOf(version));

        Assert.Equal(90m, price.Amount);
        Assert.Equal(10m, Assert.Single(price.FeatureExtras).ExtraPackAmount);
    }

    [Fact]
    public void APerSeatPlan_CostsItsModulesForEachIncludedSeat_AndOneMoreSeatCostsTheSame()
    {
        var (version, price, users) = Plan(SeatBillingModel.PerSeat, seats: 3, maxExtra: 47);

        PlanPriceAmounts.Recalculate(version, price, ModuleOf(version));

        Assert.Equal(270m, price.Amount);
        var extra = Assert.Single(price.FeatureExtras);
        Assert.Same(users, extra.PlanFeature);
        Assert.Equal(90m, extra.ExtraPackAmount);
    }

    [Fact]
    public void APerSeatPlan_ChargesEachApplicationForItsOwnSeats()
    {
        var (version, price, _) = Plan(SeatBillingModel.PerSeat, seats: 3, maxExtra: 47);
        var otherUsers = Feature(App, ApplicationFeatures.UsersCode, FeatureKind.Quota, quantity: 2, maxExtra: 0);
        version.Applications.Add(new BillingPlanApplication { Features = [otherUsers] });
        price.Modules.Add(new BillingPlanPriceModule { ModuleId = App, Amount = 40m });

        PlanPriceAmounts.Recalculate(version, price, ModuleOf(version));

        Assert.Equal(350m, price.Amount);
        // The second application sells no more seats.
        Assert.Single(price.FeatureExtras);
    }

    [Fact]
    public void AModuleThePlanNoLongerIncludes_LosesItsPrice()
    {
        var (version, price, _) = Plan(SeatBillingModel.SeatBundle, seats: 10, maxExtra: 0);
        version.Applications[0].Features.Single(feature => feature.ApplicationFeature.ModuleId == Payroll).IsEnabled = false;

        PlanPriceAmounts.Recalculate(version, price, ModuleOf(version));

        Assert.Equal(60m, price.Amount);
        Assert.Equal(Core, Assert.Single(price.Modules).ModuleId);
    }

    [Fact]
    public void SwitchingToSeats_ReplacesTheExtraUserPrice()
    {
        var (version, price, users) = Plan(SeatBillingModel.PerSeat, seats: 1, maxExtra: 5);
        price.FeatureExtras.Add(new BillingPlanPriceFeatureExtra { PlanFeature = users, BillingPlanFeatureId = users.Id, ExtraPackAmount = 10m });

        PlanPriceAmounts.Recalculate(version, price, ModuleOf(version));

        Assert.Equal(90m, Assert.Single(price.FeatureExtras).ExtraPackAmount);
    }

    private static (BillingPlanVersion Version, BillingPlanPrice Price, BillingPlanFeature Users) Plan(SeatBillingModel model, int seats, int maxExtra)
    {
        var users = Feature(Core, ApplicationFeatures.UsersCode, FeatureKind.Quota, seats, maxExtra);
        var version = new BillingPlanVersion
        {
            SeatBillingModel = model,
            Applications = [new BillingPlanApplication { Features = [users, Feature(Payroll, "loans", FeatureKind.Boolean, null, 0)] }]
        };
        var price = new BillingPlanPrice
        {
            Currency = Currency.USD,
            Modules = [new BillingPlanPriceModule { ModuleId = Core, Amount = 60m }, new BillingPlanPriceModule { ModuleId = Payroll, Amount = 30m }]
        };
        return (version, price, users);
    }

    private static BillingPlanFeature Feature(Guid moduleId, string code, FeatureKind kind, int? quantity, int maxExtra)
    {
        var id = Guid.NewGuid();
        return new BillingPlanFeature
        {
            Id = Guid.NewGuid(), ApplicationFeatureId = id, IsEnabled = true, Quantity = quantity, MaxAdditionalQuantity = maxExtra,
            ApplicationFeature = new ApplicationFeature { Id = id, ModuleId = moduleId, Code = code, Kind = kind }
        };
    }

    private static Dictionary<Guid, PlanPricedFeature> ModuleOf(BillingPlanVersion version)
        => PlanPriceAmounts.FeaturesOf(version);
}
