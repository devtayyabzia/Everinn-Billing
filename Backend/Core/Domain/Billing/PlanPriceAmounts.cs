using Billing.Core.Domain.Entities;
using Billing.Core.Domain.Entities.Billing;

namespace Billing.Core.Domain.Billing;

/// <summary>What pricing needs to know about a catalog feature.</summary>
public sealed record PlanPricedFeature(Guid ModuleId, bool IsUsers);

/// <summary>
/// Works out what a price charges from its module prices. A bundle costs the sum of its modules. A per-seat plan costs
/// each application's modules times that application's included seats, and one more seat costs the same modules again.
/// Invoices, renewals and credits only read the results: the price's Amount and its extra-user price.
/// </summary>
public static class PlanPriceAmounts
{
    /// <summary>The most extra seats of a per-seat plan without a cap. Far above any customer, and it keeps every limit a plain number.</summary>
    public const int NoSeatCap = 100_000;

    /// <summary>The catalog details of the plan's features, by application feature. The plan must be loaded with them.</summary>
    public static Dictionary<Guid, PlanPricedFeature> FeaturesOf(BillingPlanVersion version)
        => version.Applications
            .SelectMany(application => application.Features)
            .ToDictionary(
                feature => feature.ApplicationFeatureId,
                feature => new PlanPricedFeature(feature.ApplicationFeature.ModuleId, feature.ApplicationFeature.Code == ApplicationFeatures.UsersCode));

    /// <summary>The modules with a feature switched on.</summary>
    public static HashSet<Guid> IncludedModules(BillingPlanVersion version, IReadOnlyDictionary<Guid, PlanPricedFeature> catalog)
        => version.Applications.SelectMany(application => ModulesOf(application, catalog)).ToHashSet();

    /// <summary>Drops the prices of modules no longer in the plan, then sets the amount and, in a per-seat plan, the extra-user prices.</summary>
    public static void Recalculate(BillingPlanVersion version, BillingPlanPrice price, IReadOnlyDictionary<Guid, PlanPricedFeature> catalog)
    {
        var included = IncludedModules(version, catalog);
        price.Modules.RemoveAll(module => !included.Contains(module.ModuleId));
        var amounts = price.Modules.ToDictionary(module => module.ModuleId, module => module.Amount);

        var total = 0m;
        if (version.SeatBillingModel == SeatBillingModel.PerSeat)
            price.FeatureExtras.RemoveAll(extra => version.Applications.SelectMany(application => application.Features)
                .All(feature => !IsFor(extra, feature) || !SellsSeats(feature, catalog)));

        foreach (var application in version.Applications)
        {
            var modules = ModulesOf(application, catalog).Sum(moduleId => amounts.GetValueOrDefault(moduleId));
            var users = application.Features.FirstOrDefault(feature => feature.IsEnabled && catalog[feature.ApplicationFeatureId].IsUsers);
            if (version.SeatBillingModel == SeatBillingModel.SeatBundle)
            {
                total += modules;
                continue;
            }

            total += BillingPricing.LineAmount(users?.Quantity ?? 0, modules, price.Currency);
            if (users == null || !SellsSeats(users, catalog))
                continue;
            var extra = price.FeatureExtras.FirstOrDefault(existing => IsFor(existing, users));
            if (extra == null)
                price.FeatureExtras.Add(new BillingPlanPriceFeatureExtra { PlanFeature = users, ExtraPackAmount = modules });
            else
                extra.ExtraPackAmount = modules;
        }
        price.Amount = total;
    }

    // Features are matched by reference as well as id, because a feature added in the same save has no id yet.
    public static bool IsFor(BillingPlanPriceFeatureExtra extra, BillingPlanFeature feature)
        => ReferenceEquals(extra.PlanFeature, feature) || (feature.Id != Guid.Empty && extra.BillingPlanFeatureId == feature.Id);

    private static bool SellsSeats(BillingPlanFeature feature, IReadOnlyDictionary<Guid, PlanPricedFeature> catalog)
        => feature is { IsEnabled: true, IsUnlimited: false, MaxAdditionalQuantity: > 0 } && catalog[feature.ApplicationFeatureId].IsUsers;

    private static HashSet<Guid> ModulesOf(BillingPlanApplication application, IReadOnlyDictionary<Guid, PlanPricedFeature> catalog)
        => application.Features.Where(feature => feature.IsEnabled).Select(feature => catalog[feature.ApplicationFeatureId].ModuleId).ToHashSet();
}
